# Hours sheet

Our own component for [Punchcard](../README.md): a week of projects and days, edited like a spreadsheet and saved at once.
**Status: design.**

The sheet does not know about approval or roles. It gets rows, days, current hours and what is editable, and reports
changes. A supervisor sees the same sheet read-only.

```text
 Cleo · week 41 · October 2026 · Draft               1 change   [Undo]  [Save]
+---------------------------+-------+-------+-------+-------+-------+-------+-------+--------+
| Project                   | Mon 5 | Tue 6 | Wed 7 | Thu 8 | Fri 9 | Sat10 | Sun11 |  Week  |
+---------------------------+-------+-------+-------+-------+-------+-------+-------+--------+
| PRJ-03 Invoice archive    |  8:00 |  8:00 | ///// | ///// | ///// | ///// | ///// |  16:00 |
| PRJ-07 Warehouse labels   | ///// | ///// |  8:00 |  8:00 | [6:00]|       |       |  22:00 |
+---------------------------+-------+-------+-------+-------+-------+-------+-------+--------+
| Together                  |  8:00 |  8:00 |  8:00 |  8:00 |  6:00 |       |       |  38:00 |
+---------------------------+-------+-------+-------+-------+-------+-------+-------+--------+
```

## The sheet

| Part | Behaviour |
|---|---|
| Rows | the projects the person is assigned to in this week, in a fixed order; a project they left stays until the end of the week |
| Columns | Monday to Sunday and the week total; a row "Together" at the bottom |
| Cell | the total hours of that project and day; empty when zero |
| Grey cell | outside the assignment or the project dates, in the future, or in a sent month |
| Header | the person, the week, the status of its month or months, the number of changes, **Undo**, **Save** and **Send** |
| Week change | previous, next, today; Page Up and Page Down; with unsaved changes it asks first |

A week that belongs to two months shows both statuses. Days of a sent month are read-only while the other days stay open.

## Cell states

| State | Looks | Means |
|---|---|---|
| saved | plain | as in the database |
| changed | coloured background | typed, not saved yet |
| problem | red border and message | the last save refused this cell |
| conflict | orange border | changed in another tab or by another save; shows both numbers to choose from |

Every state has a sign as well as a colour.

## Typing

- `8`, `7:30`, `7,5` and `7.5` mean the same; steps of 15 minutes. `7:20` is refused at once with the reason.
- Deleting the number or typing `0` clears the cell.
- Sums of the day and the week change while typing, from the typed numbers. A day above 24 hours is marked before saving.
- The note of a cell is optional and opens with Shift+Enter, or with the small button in the cell's corner: a popover
  with at most 500 characters. **Done** keeps it as a change of the sheet, like a typed number: it counts in the
  changes, **Undo** takes it back, **Save** sends it with the hours, leaving the week asks first, and a conflict covers
  it. Escape or **Cancel** change nothing; the focus goes back to the cell. Escape in the cell takes back the number, not
  a new note.
- A note belongs to hours: a cell of 0 hours is deleted with its note, so without hours the note waits for them. In a
  closed cell (a sent or approved month, outside the assignment) the note is only read.

## Saving

- **Save** sends only changed cells, each with the row version it got with the week; an empty cell sends `null`. The
  page never makes up a version ([what is sent](recording-hours.md#new-cells-and-row-versions)).
- After a save, **Save** waits until the week is reloaded with the new row versions.
- The whole save succeeds or nothing is written. Problems come back all at once, each on its cell, and the typed numbers
  stay.
- After a successful save the sheet reloads the week from the API, so it never shows a number the reports do not have.
- **Undo** works before saving: it takes back the last typed change. After saving, a correction is typing the right number.
- A retry after a timeout sends the same cells: the numbers are already saved, so `MERGE` writes nothing the second time.

## Keyboard

| Keys | Action |
|---|---|
| Arrows, Tab | move between cells |
| digits | start typing in the cell |
| Enter | confirm and go down |
| Escape | cancel typing in the cell |
| Shift+Enter | the note of the cell |
| Delete | clear the cell |
| Ctrl+S | save |
| Ctrl+Z | undo the last typed change |
| Ctrl+C, Ctrl+V | copy and paste a range as tab-separated text, for example from a spreadsheet |
| Page Up, Page Down | previous, next week |

On a Mac, Cmd replaces Ctrl.

## Built

- **Dates:** texts like `2026-10-09`, never moments in time, so the change of clocks or a browser in another time zone cannot
  move hours to another day.
- **From the API, not decided by the page:** which cells are editable, the numbers, row versions and months.
- **Accessibility:** a real HTML table with the roles of an accessible grid, one cell with focus at a time. A screen reader
  says the project, the day, the hours and the state.
- **Look:** colours and controls from HeroUI, in light and dark mode.
- **On a phone:** a list of days with their projects and a number field for each; the same Save.

## Tests

- **Without a browser:** reading hours in every form, steps of 15 minutes, which cells are open for a week across two
  months, building the list of changed cells.
- **In a browser (Playwright):** type and save; save twice; clear a cell; a bad cell keeps all typed numbers; a conflict
  from a second tab; paste from a spreadsheet; a week across two months with one of them sent; the list on a narrow screen.
- **Accessibility:** an automatic check, and filling a week with the keyboard only.
