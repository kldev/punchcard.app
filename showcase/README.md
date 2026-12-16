# Showcase

Punchcard to look at, in one command: SQL Server, the Liquibase migrations, the seed (the administrator and the demo
scenario *software-house*) and the API with the React page, all built from this repository. No `.env`, no .NET or Node on
the machine: only Docker.

```bash
showcase/run.sh            # build and start, wait for it: http://localhost:8090
showcase/run.sh stop       # stop it, keep the data
showcase/run.sh start      # start it again without building
showcase/run.sh status     # the containers
showcase/run.sh logs app   # follow the logs (of all services, or the ones named)
showcase/run.sh down       # remove it with its data
```

In PowerShell: `showcase/run.ps1` with the same commands. Without the scripts:
`docker compose -f showcase/docker-compose.yml up -d --build`.

## Accounts

| Username | Password | Who |
|---|---|---|
| `administrator` | `admin512!` | owner (the seeded account) |
| `arkadiusz.palka` | `demo512!` | owner |
| `natanael.zukowska` | `demo512!` | manager: projects and assignments |
| `wawrzyniec.kaczmarski` | `demo512!` | a supervisor: approves the months of their people |
| `elzbieta.maslowska` | `demo512!` | an employee |

Every person of the scenario (People and accounts) signs in with `demo512!`; `klaudia.skora` has to change it first.
The scenario's dates follow today: the hours, months sent, approved and returned, and the notifications are there on the
first visit.

## Settings

Environment variables, or a `showcase/.env` file:

| Variable | Default | |
|---|---|---|
| `SHOWCASE_PORT` | `8090` | the port of the page |
| `ADMIN_PASSWORD` | `admin512!` | the password of `administrator` |
| `DEMO_PASSWORD` | `demo512!` | the password of the scenario's people |
| `SA_PASSWORD` | `Showcase-Sa-512!` | SQL Server's `sa` |
| `MSSQL_MEMORY_LIMIT_MB` | `2048` | |
| `TZ` | `Europe/Warsaw` | |

The passwords take effect when the data is created: after changing them, `run.sh down` and `run.sh` again.

The passwords are known, so this is for a laptop, not a server. The database has no port on the host. The compose
project is `punchcard-showcase`, apart from the development stack (`punchcard`) and the e2e stack (`punchcard-e2e`).
