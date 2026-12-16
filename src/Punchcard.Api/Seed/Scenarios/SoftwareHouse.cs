using System.Globalization;
using System.Text;
using Bogus;
using Microsoft.EntityFrameworkCore;
using Punchcard.Api.Common;
using Punchcard.Api.Features.Accounts;
using Punchcard.Api.Features.Assignments;
using Punchcard.Api.Features.Employees;
using Punchcard.Api.Features.Hours;
using Punchcard.Api.Features.Months;
using Punchcard.Api.Features.Projects;
using Punchcard.Api.Persistence;
using Punchcard.Api.Persistence.Read;
using Punchcard.Api.Security;

namespace Punchcard.Api.Seed.Scenarios;

/// <summary>
/// software-house: a small software house of 23 people over the last four months and this one, with names from Bogus
/// (Polish, a fixed seed: the same people and hours every time, the dates move with today).
/// <list type="bullet">
/// <item>People: an owner (the CEO), a manager, three team leads with their teams, two people in the office. One left
/// in the middle of a month (blocked account), one starts this month (temporary password).</item>
/// <item>Projects: active ones for clients and internal work; one closed, one on hold, one planned for next month, one
/// nobody is on any more and one nobody was ever on.</item>
/// <item>Hours: working days with holidays, leave, sick days, overtime, notes, one 13-hour day of a release.</item>
/// <item>Months: older ones approved (one after a return, one reopened by the owner); last month approved, sent,
/// returned, taken back or not sent yet; this month being filled in.</item>
/// </list>
/// Everything goes through the procedures as the person who would do it: the administrator sets the company up,
/// everybody records and sends their own hours, supervisors decide. Runs once: skipped when the project INT-01 exists.
/// </summary>
public sealed class SoftwareHouse(TimeProvider time, ILogger<SoftwareHouse> logger) : ISeedScenario
{
    public const string ScenarioName = "software-house";

    /// <summary>The project whose existence says the scenario ran.</summary>
    public const string Marker = "INT-01";

    private const string Administrator = "administrator";

    public string Name => ScenarioName;

    private readonly Faker faker = new("pl") { Random = new Randomizer(512) };
    private readonly HashSet<string> usernames = new(StringComparer.Ordinal);

    private DateOnly today;
    private DateOnly start; // the first day of the first month with hours
    private DateOnly thisMonth;

    public async Task<int> RunAsync(IServiceScopeFactory scopes, string password, CancellationToken ct)
    {
        today = CompanyCalendar.Today(time);
        thisMonth = CompanyCalendar.MonthOf(today);
        start = thisMonth.AddMonths(-4);

        var administratorId = await scopes.RunAsync(
            async (_, read) =>
                await read.Projects.AnyAsync(p => p.Code == Marker, ct)
                    ? (long?)null
                    : await read.Accounts.WithUsername(Administrator).Select(a => a.Id).SingleAsync(ct),
            ct
        );
        if (administratorId is not { } admin)
        {
            logger.LogInformation("Seed: scenario {Scenario} is there already ({Marker} exists)", Name, Marker);
            return 0;
        }

        var company = Company();
        await scopes.RunAsAsync(admin, (db, _) => SetUpAsync(db, company, Passwords.Hash(password), ct), ct);
        logger.LogInformation(
            "Seed: {Scenario}: {People} people, {Projects} projects, {Assignments} assignments",
            Name,
            company.People.Count,
            company.Projects.Count,
            company.People.Sum(p => p.Assignments.Count)
        );

        var cells = 0;
        foreach (var person in company.People)
            cells += await scopes.RunAsAsync(person.AccountId, (db, _) => RecordAsync(db, person, ct), ct);
        logger.LogInformation("Seed: {Scenario}: {Cells} hours cells", Name, cells);

        var months = await MonthsAsync(scopes, company, admin, ct);
        logger.LogInformation("Seed: {Scenario}: {Months} months sent", Name, months);

        await scopes.RunAsAsync(admin, (db, _) => FinishAsync(db, company, Passwords.Hash(password), ct), ct);
        logger.LogInformation(
            "Seed: {Scenario} done; every account signs in with Seed__ScenarioPassword, {Newcomer} must change it",
            Name,
            company.Newcomer.Username
        );
        return 0;
    }

    // ---------------------------------------------------------------- the company

    private sealed class Person(string name, string username, DateOnly from, DateOnly? to, Person? supervisor)
    {
        public string Name { get; } = name;
        public string Username { get; } = username;
        public DateOnly From { get; } = from;
        public DateOnly? To { get; } = to;
        public Person? Supervisor { get; } = supervisor;
        public List<string> Roles { get; } = [];
        public List<Assignment> Assignments { get; } = [];
        public HashSet<DateOnly> DaysOff { get; } = [];

        /// <summary>A release day: 13 hours on the main project.</summary>
        public DateOnly? ReleaseDay { get; set; }
        public long EmployeeId { get; set; }
        public long AccountId { get; set; }

        public bool Employed(DateOnly day) => day >= From && (To is null || day <= To);
    }

    private sealed record Assignment(string Code, DateOnly From, DateOnly? To)
    {
        public bool Covers(DateOnly day) => day >= From && (To is null || day <= To);
    }

    private sealed record Project(
        string Code,
        string Name,
        DateOnly StartsOn,
        DateOnly? EndsOn,
        int? PlannedHours,
        string Status,
        IReadOnlyList<string> Notes
    );

    private sealed class CompanyData
    {
        public List<Person> People { get; } = [];
        public List<Project> Projects { get; } = [];
        public required Person Ceo { get; init; }
        public required Person Manager { get; init; }
        public required List<Person> Leads { get; init; }
        public required List<List<Person>> Teams { get; init; }
        public required List<Person> Office { get; init; }
        public required Person Leaver { get; init; }
        public required Person Newcomer { get; init; }

        /// <summary>The project put on hold on this day: its people leave it then.</summary>
        public DateOnly HoldOn { get; set; }

        public Project ProjectOf(string code) => Projects.Single(p => p.Code == code);
    }

    private static readonly string[] WorkNotes =
    [
        "Spotkanie z klientem",
        "Code review",
        "Poprawki po testach",
        "Planowanie sprintu",
        "Wdrożenie na środowisko testowe",
        "Analiza wymagań",
        "Naprawa błędu zgłoszonego przez klienta",
        "Dokumentacja API",
        "Refinement backlogu",
        "Testy wydajnościowe",
    ];

    private static readonly string[] InternalNotes =
    [
        "Spotkanie zespołu",
        "Szkolenie wewnętrzne",
        "Rozmowa rekrutacyjna",
        "Onboarding nowej osoby",
        "Sprawy administracyjne",
        "Ocena roczna",
    ];

    private CompanyData Company()
    {
        var years = start.AddYears(-3);
        var ceo = NewPerson(years, null, null);
        ceo.Roles.Add(AccountRole.Owner);
        var manager = NewPerson(years.AddMonths(4), null, ceo);
        manager.Roles.Add(AccountRole.Manager);
        var leads = Enumerable.Range(0, 3).Select(i => NewPerson(years.AddMonths(8 + 5 * i), null, manager)).ToList();
        var teams = leads
            .Select(
                (lead, i) =>
                    Enumerable
                        .Range(0, i == 2 ? 4 : 5)
                        .Select(_ => NewPerson(start.AddDays(-faker.Random.Int(60, 900)), null, lead))
                        .ToList()
            )
            .ToList();
        var office = Enumerable.Range(0, 2).Select(_ => NewPerson(years.AddMonths(2), null, ceo)).ToList();
        var leaver = NewPerson(start.AddYears(-1), thisMonth.AddMonths(-2).AddDays(13), leads[1]);
        var newcomer = NewPerson(thisMonth, null, leads[0]);
        teams[1].Add(leaver);
        teams[0].Add(newcomer);

        var company = new CompanyData
        {
            Ceo = ceo,
            Manager = manager,
            Leads = leads,
            Teams = teams,
            Office = office,
            Leaver = leaver,
            Newcomer = newcomer,
        };
        company.People.AddRange([ceo, manager, .. office, .. leads, .. teams.SelectMany(t => t)]);

        var lastMonth = thisMonth.AddMonths(-1);
        var twoMonthsAgo = thisMonth.AddMonths(-2);
        company.HoldOn = lastMonth.AddDays(9);
        company.Projects.AddRange([
            new("INT-01", "Prace wewnętrzne", start.AddYears(-3), null, null, ProjectStatus.Active, InternalNotes),
            Client("PRJ-01", "Sklep internetowy dla {0}", start.AddMonths(-2), null, 1600, ProjectStatus.Active),
            Client("PRJ-02", "Aplikacja mobilna {0}", start.AddMonths(-1), null, 900, ProjectStatus.Active),
            Client("PRJ-03", "Portal klienta {0}", start, null, 700, ProjectStatus.Active),
            Client("PRJ-04", "Integracja z ERP {0}", start.AddMonths(1), null, 320, ProjectStatus.Active),
            Client("PRJ-05", "Migracja do chmury {0}", twoMonthsAgo, null, 240, ProjectStatus.Active),
            Client(
                "PRJ-06",
                "Archiwum faktur {0}",
                start.AddMonths(-3),
                lastMonth.AddDays(-1),
                400,
                ProjectStatus.Closed
            ),
            Client("PRJ-07", "System rezerwacji {0}", start, null, 500, ProjectStatus.OnHold),
            Client("PRJ-08", "Panel analityczny {0}", thisMonth.AddMonths(1), null, 600, ProjectStatus.Planned),
            Client("PRJ-09", "Utrzymanie systemu {0}", start.AddMonths(-6), null, null, ProjectStatus.Active),
            Client("PRJ-10", "Strona kariery {0}", lastMonth, null, 120, ProjectStatus.Active),
        ]);

        // Who is on what. Everybody does internal work; the dates are cut to the project and the employment.
        foreach (var person in company.People)
            Assign(company, person, "INT-01");
        Assign(company, manager, "PRJ-01");
        foreach (var person in teams[0].Prepend(leads[0]))
            Assign(company, person, "PRJ-01");
        foreach (var person in teams[0].Take(2).Prepend(leads[0]))
            Assign(company, person, "PRJ-04");
        foreach (var person in teams[0].Skip(2).Take(2))
            Assign(company, person, "PRJ-09", to: lastMonth.AddDays(-1)); // nobody since last month
        foreach (var person in teams[1].Prepend(leads[1]))
            Assign(company, person, "PRJ-02");
        foreach (var person in teams[1].Take(3))
            Assign(company, person, "PRJ-05");
        foreach (var person in teams[2].Prepend(leads[2]))
        {
            Assign(company, person, "PRJ-03");
            Assign(company, person, "PRJ-06");
            Assign(company, person, "PRJ-07", to: company.HoldOn);
        }
        foreach (var person in teams[2].Take(1).Prepend(leads[2]))
            Assign(company, person, "PRJ-08");

        foreach (var person in company.People)
            PlanDaysOff(person);
        // A release that took the evening: the lead of the second team, on a Thursday two months ago.
        var release = twoMonthsAgo.AddDays(19);
        while (release.DayOfWeek != DayOfWeek.Thursday || Holiday(release))
            release = release.AddDays(1);
        leads[1].DaysOff.Remove(release);
        leads[1].ReleaseDay = release;
        return company;
    }

    private Project Client(string code, string name, DateOnly startsOn, DateOnly? endsOn, int? planned, string status)
    {
        var client = faker.Company.CompanyName();
        return new(
            code,
            string.Format(CultureInfo.InvariantCulture, name, client),
            startsOn,
            endsOn,
            planned,
            status,
            WorkNotes
        );
    }

    private static void Assign(CompanyData company, Person person, string code, DateOnly? to = null)
    {
        var project = company.ProjectOf(code);
        var from = Max(person.From, project.StartsOn);
        DateOnly? end = Min(Min(person.To, project.EndsOn), to);
        if (end is null || end >= from)
            person.Assignments.Add(new Assignment(code, from, end));
    }

    private Person NewPerson(DateOnly from, DateOnly? to, Person? supervisor)
    {
        var gender = faker.PickRandom<Bogus.DataSets.Name.Gender>();
        var first = faker.Name.FirstName(gender);
        var last = faker.Name.LastName(gender);
        // Polish surnames such as Kowalski take -a for a woman.
        if (
            gender == Bogus.DataSets.Name.Gender.Female
            && (last.EndsWith("ski") || last.EndsWith("cki") || last.EndsWith("dzki"))
        )
            last = last[..^1] + "a";
        return new Person($"{first} {last}", NewUsername(first, last), from, to, supervisor);
    }

    /// <summary>name.surname in ASCII, made unique with a number.</summary>
    private string NewUsername(string first, string last)
    {
        var name = Ascii($"{first}.{last}");
        name = name[..Math.Min(name.Length, Username.MaxLength - 2)];
        var username = name;
        for (var i = 2; !usernames.Add(username); i++)
            username = $"{name}{i}";
        return username;
    }

    private static string Ascii(string text)
    {
        var ascii = new StringBuilder();
        foreach (var c in text.ToLowerInvariant().Replace('ł', 'l').Normalize(NormalizationForm.FormD))
            if (c is (>= 'a' and <= 'z') or (>= '0' and <= '9') or '.' or '-')
                ascii.Append(c);
        return ascii.ToString();
    }

    /// <summary>A week of leave for most, and a sick day now and then.</summary>
    private void PlanDaysOff(Person person)
    {
        if (faker.Random.Bool(0.7f))
        {
            var monday = CompanyCalendar.WeekOf(start.AddDays(faker.Random.Int(7, today.DayNumber - start.DayNumber)));
            for (var i = 0; i < 5; i++)
                person.DaysOff.Add(monday.AddDays(i));
        }
        for (var day = start; day <= today; day = day.AddDays(1))
            if (faker.Random.Bool(0.03f))
                person.DaysOff.Add(day);
    }

    // ---------------------------------------------------------------- set up, as the administrator

    private async Task<int> SetUpAsync(DbSession db, CompanyData company, string hash, CancellationToken ct)
    {
        foreach (var person in company.People)
        {
            person.EmployeeId = await db.CallAsync(
                new EmployeeCreate(person.Name, person.From, person.To, person.Supervisor?.EmployeeId),
                ct
            );
            person.AccountId = await db.CallAsync(new AccountsCreate(person.EmployeeId, person.Username, hash), ct);
            foreach (var role in person.Roles)
                await db.CallAsync(new AccountRoleAdd(person.AccountId, role), ct);
        }

        // Hours are recorded only on active projects: every project starts now and gets its final status at the end.
        foreach (var project in company.Projects)
        {
            await db.CallAsync(
                new ProjectCreate(
                    project.Code,
                    project.Name,
                    project.StartsOn,
                    project.EndsOn,
                    project.PlannedHours * 60
                ),
                ct
            );
            if (project.Status != ProjectStatus.Planned)
                await db.CallAsync(new ProjectStatusChange(project.Code, ProjectStatus.Active), ct);
        }

        foreach (var person in company.People)
        foreach (var assignment in person.Assignments)
            await db.CallAsync(
                new AssignmentCreate(person.EmployeeId, assignment.Code, assignment.From, assignment.To),
                ct
            );
        return 0;
    }

    // ---------------------------------------------------------------- hours, as each person

    private async Task<int> RecordAsync(DbSession db, Person person, CancellationToken ct)
    {
        var cells = new List<HoursCell>();
        for (var day = Max(start, person.From); day <= today && person.Employed(day); day = day.AddDays(1))
            cells.AddRange(Day(person, day));

        foreach (var week in cells.GroupBy(c => CompanyCalendar.WeekOf(c.Day)))
            await db.CallAsync(new HoursWeekSave(week.Key, [.. week]), ct);
        return cells.Count;
    }

    private IEnumerable<HoursCell> Day(Person person, DateOnly day)
    {
        if (day.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday || Holiday(day) || person.DaysOff.Contains(day))
            return [];
        var codes = person.Assignments.Where(a => a.Covers(day)).Select(a => a.Code).Distinct().ToList();
        if (codes.Count == 0)
            return [];

        var minutes = faker.Random.Double() switch
        {
            < 0.10 => faker.PickRandom(360, 390, 420, 450),
            < 0.22 => faker.PickRandom(510, 540, 570, 600),
            _ => 480,
        };
        if (day == person.ReleaseDay)
            return [Cell(codes.First(c => c != "INT-01"), day, 780, ["Wdrożenie produkcyjne, praca do wieczora"])];
        var clients = codes.Where(c => c != "INT-01").ToList();
        var internalMinutes =
            clients.Count == 0 ? minutes
            : faker.Random.Bool(0.35f) ? faker.PickRandom(30, 45, 60, 90)
            : 0;

        var cells = new List<HoursCell>();
        if (internalMinutes > 0)
            cells.Add(Cell("INT-01", day, internalMinutes, InternalNotes));
        var shares = Split(minutes - internalMinutes, clients.Count);
        for (var i = 0; i < clients.Count; i++)
            if (shares[i] > 0)
                cells.Add(Cell(clients[i], day, shares[i], WorkNotes));
        return cells;
    }

    private HoursCell Cell(string code, DateOnly day, int minutes, string[] notes) =>
        new(code, day, minutes, faker.Random.Bool(0.12f) ? faker.PickRandom(notes) : null, null);

    /// <summary>The minutes in quarter-hours among the projects; the first, the main one, gets the most.</summary>
    private int[] Split(int minutes, int parts)
    {
        if (parts == 0)
            return [];
        var weights = Enumerable
            .Range(0, parts)
            .Select(i => faker.Random.Double(0.5, 1.5) * (i == 0 ? 2 : 1))
            .ToArray();
        var quarters = minutes / 15;
        var shares = weights.Select(w => (int)(quarters * w / weights.Sum())).ToArray();
        shares[0] += quarters - shares.Sum();
        return [.. shares.Select(q => q * 15)];
    }

    /// <summary>Polish public holidays, Easter Monday and Corpus Christi included.</summary>
    private static bool Holiday(DateOnly day)
    {
        if (
            (day.Month, day.Day)
            is
                (1, 1)
                or
                (1, 6)
                or
                (5, 1)
                or
                (5, 3)
                or
                (8, 15)
                or
                (11, 1)
                or
                (11, 11)
                or
                (12, 24)
                or
                (12, 25)
                or
                (12, 26)
        )
            return true;
        var easter = Easter(day.Year);
        return day == easter.AddDays(1) || day == easter.AddDays(60);
    }

    /// <summary>Easter Sunday (the Gregorian computus).</summary>
    private static DateOnly Easter(int year)
    {
        int a = year % 19,
            b = year / 100,
            c = year % 100,
            d = b / 4,
            e = b % 4,
            f = (b + 8) / 25,
            g = (b - f + 1) / 3;
        int h = (19 * a + b - d - g + 15) % 30,
            i = c / 4,
            k = c % 4,
            l = (32 + 2 * e + 2 * i - h - k) % 7;
        int m = (a + 11 * h + 22 * l) / 451,
            month = (h + l - 7 * m + 114) / 31,
            dayOfMonth = (h + l - 7 * m + 114) % 31 + 1;
        return new DateOnly(year, month, dayOfMonth);
    }

    // ---------------------------------------------------------------- months, as each person and their supervisor

    private async Task<int> MonthsAsync(
        IServiceScopeFactory scopes,
        CompanyData company,
        long admin,
        CancellationToken ct
    )
    {
        var lastMonth = thisMonth.AddMonths(-1);
        var returned = (Person: company.Teams[0][0], Month: start.AddMonths(1));
        var reopened = (Person: company.Teams[2][1], Month: thisMonth.AddMonths(-2));
        var waiting = new[] { company.Teams[0][1], company.Teams[1][0], company.Leads[1], company.Office[1] };
        var returnedLastMonth = company.Teams[2][0];
        var notSent = company.Teams[0][2];
        var takenBack = company.Teams[1][1];
        var sent = 0;

        for (var month = start; month <= lastMonth; month = month.AddMonths(1))
            foreach (var person in company.People)
            {
                if (!await HasHoursAsync(scopes, person, month, ct) || (month == lastMonth && person == notSent))
                    continue;
                // A person without a supervisor (the CEO) has their months decided by an owner: the administrator.
                var decider = person.Supervisor?.AccountId ?? admin;
                var send = (string? comment) =>
                    scopes.RunAsAsync(
                        person.AccountId,
                        (db, read) => SendAsync(db, read, person, month, comment, ct),
                        ct
                    );
                sent++;

                if (month == lastMonth && person == takenBack)
                {
                    var version = await send(null);
                    await scopes.RunAsAsync(
                        person.AccountId,
                        (db, _) =>
                            db.CallAsync(
                                new MonthTakeBack(
                                    month,
                                    version,
                                    "Zapomniałem dopisać piątku, poprawię i wyślę jeszcze raz."
                                ),
                                ct
                            ),
                        ct
                    );
                    continue;
                }

                var leave = person.DaysOff.Count(d => CompanyCalendar.MonthOf(d) == month) >= 3;
                var v = await send(leave ? "W tym miesiącu był urlop, stąd mniej godzin." : null);
                if (month == lastMonth && waiting.Contains(person))
                    continue; // sent, waiting for the supervisor

                if (month == lastMonth && person == returnedLastMonth)
                {
                    await Decide(
                        decider,
                        new MonthReturn(
                            person.EmployeeId,
                            month,
                            v,
                            "Dwa dni są wpisane na zły projekt (PRJ-07 zamiast PRJ-03), popraw proszę."
                        )
                    );
                    continue;
                }

                if (person == returned.Person && month == returned.Month)
                {
                    v = await Decide(
                        decider,
                        new MonthReturn(person.EmployeeId, month, v, "Brakuje sobotniego wdrożenia, uzupełnij proszę.")
                    );
                    var saturday = LastSaturday(month);
                    await scopes.RunAsAsync(
                        person.AccountId,
                        (db, _) =>
                            db.CallAsync(
                                new HoursWeekSave(
                                    CompanyCalendar.WeekOf(saturday),
                                    [
                                        new HoursCell(
                                            "PRJ-01",
                                            saturday,
                                            180,
                                            "Wdrożenie produkcyjne poza godzinami pracy",
                                            null
                                        ),
                                    ]
                                ),
                                ct
                            ),
                        ct
                    );
                    v = await send("Uzupełnione, dopisałem sobotnie wdrożenie.");
                    await Decide(decider, new MonthApprove(person.EmployeeId, month, v, "Dzięki, zatwierdzam."));
                    continue;
                }

                v = await Decide(decider, new MonthApprove(person.EmployeeId, month, v, null));
                if (person == reopened.Person && month == reopened.Month)
                {
                    v = await Decide(
                        company.Ceo.AccountId,
                        new MonthReopen(
                            person.EmployeeId,
                            month,
                            v,
                            "Klient pyta o godziny na PRJ-07, sprawdź je proszę jeszcze raz."
                        )
                    );
                    v = await send("Sprawdzone, godziny się zgadzają.");
                    await Decide(decider, new MonthApprove(person.EmployeeId, month, v, null));
                }
            }
        return sent;

        Task<byte[]> Decide(long accountId, IProcedure<byte[]> action) =>
            scopes.RunAsAsync(accountId, (db, _) => db.CallAsync(action, ct), ct);
    }

    private static async Task<byte[]> SendAsync(
        DbSession db,
        ReadDbContext read,
        Person person,
        DateOnly month,
        string? comment,
        CancellationToken ct
    )
    {
        var version = await read
            .Months.Where(m => m.EmployeeId == person.EmployeeId && m.Month == month)
            .Select(m => m.RowVersion)
            .SingleAsync(ct);
        return await db.CallAsync(new MonthSend(month, version, comment), ct);
    }

    private static Task<bool> HasHoursAsync(
        IServiceScopeFactory scopes,
        Person person,
        DateOnly month,
        CancellationToken ct
    ) =>
        scopes.RunAsAsync(
            person.AccountId,
            (_, read) =>
                read.Months.AnyAsync(m => m.EmployeeId == person.EmployeeId && m.Month == month && m.Minutes > 0, ct),
            ct
        );

    private static DateOnly LastSaturday(DateOnly month)
    {
        var day = month.AddMonths(1).AddDays(-1);
        while (day.DayOfWeek != DayOfWeek.Saturday)
            day = day.AddDays(-1);
        return day;
    }

    // ---------------------------------------------------------------- the end, as the administrator

    private static async Task<int> FinishAsync(DbSession db, CompanyData company, string hash, CancellationToken ct)
    {
        await db.CallAsync(new ProjectStatusChange("PRJ-07", ProjectStatus.OnHold), ct);
        await db.CallAsync(new ProjectStatusChange("PRJ-06", ProjectStatus.Closed), ct);
        await db.CallAsync(new AccountStatusChange(company.Leaver.AccountId, AccountStatus.Blocked), ct);
        // A temporary password: the newcomer changes it at the first sign-in.
        await db.CallAsync(new AccountPasswordReset(company.Newcomer.AccountId, hash), ct);
        return 0;
    }

    private static DateOnly Max(DateOnly a, DateOnly b) => a > b ? a : b;

    private static DateOnly? Min(DateOnly? a, DateOnly? b) =>
        a is null ? b
        : b is null ? a
        : a < b ? a
        : b;
}
