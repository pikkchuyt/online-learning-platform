# LearnHub — платформа онлайн-навчання

Наскрізний проєкт дисципліни ОК20 «Розробка клієнт-серверних застосунків» (семестр 7, варіант 4 — «Платформа онлайн-навчання»).

Викладачі створюють курси й уроки, студенти записуються на курси, проходять уроки й тести, а система відстежує їхній прогрес.

## Стек

- C# 14 / .NET 10, ASP.NET Core Web API (контролери)
- Entity Framework Core 10 + PostgreSQL (Npgsql)
- Вбудовані .NET analyzers + `.editorconfig` (стиль перевіряється під час збірки, попередження = помилки)

## Структура

```
src/
  LearnHub.Domain          сутності, enum-и, інтерфейси репозиторіїв (без залежностей від EF)
  LearnHub.Application     сервіси бізнес-логіки та DTO
  LearnHub.Infrastructure  EF Core: AppDbContext, конфігурації, міграції, репозиторії
  LearnHub.Api             контролери, Program.cs, конфігурація
docs/                      ER-діаграма, звіти етапів
```

Потік запиту: **контролер → сервіс → репозиторій → AppDbContext → PostgreSQL**.

## Модель даних

![ER-діаграма](docs/er-diagram.png)

Сутності: `User` (ролі Student / Teacher / Admin), `Course`, `Lesson`, `Enrollment`, `LessonProgress` (Progress), `Quiz`, `QuizQuestion`. Джерело діаграми — [`docs/er-diagram.mmd`](docs/er-diagram.mmd).

## Запуск з нуля

Потрібно: .NET 10 SDK, PostgreSQL 16 (локально або через Docker).

```bash
# 1. База даних (або власний PostgreSQL)
cp .env.example .env          # задайте POSTGRES_PASSWORD
docker compose up -d db

# 2. Інструменти (dotnet-ef фіксується в dotnet-tools.json)
dotnet tool restore

# 3. Рядок підключення — тільки через змінну оточення, не в репозиторії
export ConnectionStrings__Default="Host=localhost;Port=5432;Database=learnhub;Username=postgres;Password=<пароль>"

# 4. Міграції
dotnet ef database update --project src/LearnHub.Infrastructure --startup-project src/LearnHub.Api

# 5. Запуск
dotnet run --project src/LearnHub.Api --launch-profile http
curl http://localhost:5080/health
```

У середовищі Development застосунок під час старту сам застосовує міграції й додає демо-дані (3 користувачі, 1 курс із 2 уроками).

### Змінні оточення

| Змінна | Призначення |
|---|---|
| `ConnectionStrings__Default` | рядок підключення до PostgreSQL |
| `ASPNETCORE_ENVIRONMENT` | `Development` / `Production` |

### Перевірка коду

```bash
dotnet build            # analyzers + code style, попередження зупиняють збірку
dotnet format --verify-no-changes
```

## Endpoints

| Метод | Шлях | Опис |
|---|---|---|
| GET | `/health` | стан застосунку й підключення до БД (200 / 503) |
| GET | `/api/courses` | список курсів: `search`, `category`, `teacherId`, `isPublished`, `sortBy=title\|createdAt\|students`, `order=asc\|desc`, `page`, `pageSize` (1–100) |
| GET | `/api/courses/{id}` | курс із викладачем і переліком уроків |
| POST / PUT / DELETE | `/api/courses[/{id}]` | створення, оновлення, видалення курсу |
| GET / POST | `/api/courses/{courseId}/lessons` | уроки курсу / новий урок |
| GET / PUT / DELETE | `/api/lessons/{id}` | урок |
| GET / POST | `/api/courses/{courseId}/enrollments` | записи на курс / записати студента |
| GET / DELETE | `/api/enrollments/{id}` | прогрес за записом / скасувати запис |
| POST | `/api/enrollments/{id}/progress` | позначити урок пройденим |
| POST | `/api/lessons/{lessonId}/quizzes` | створити тест до уроку |
| GET / DELETE | `/api/quizzes/{id}` | тест (без правильних відповідей) |
| POST | `/api/quizzes/{id}/submit` | надіслати відповіді; складений тест зараховує урок |

### Формат помилок

Усі помилки повертаються як `application/problem+json` (RFC 7807 / RFC 9457) з `traceId`, без стеку викликів.

| Код | Коли |
|---|---|
| 400 | невалідне тіло / параметри (`ValidationProblemDetails` зі словником `errors`) |
| 404 | ресурс не знайдено |
| 409 | конфлікт: повторний запис на курс, зайнятий порядковий номер уроку, видалення курсу зі студентами |
| 422 | порушено бізнес-правило: запис на неопублікований курс, урок з іншого курсу, публікація курсу без уроків |
| 500 | неочікувана помилка (деталі лише в журналі сервера) |

## Історія етапів

### Етап 1 — ініціалізація проєкту та модель даних
- рішення з 4 проєктів (Domain / Application / Infrastructure / Api), спільні налаштування у `Directory.Build.props`;
- статичний аналіз і форматування (`.editorconfig`, `EnforceCodeStyleInBuild`, `TreatWarningsAsErrors`);
- доменна модель із 7 сутностей, ER-діаграма;
- EF Core + PostgreSQL, перша міграція `InitialCreate`;
- репозиторний і сервісний шари, `GET /health` з перевіркою БД.

### Етап 2 — CRUD, зв'язки, обробка помилок
- повний CRUD для курсів, уроків і тестів; записи на курс і фіксація прогресу;
- зв'язки один-до-багатьох (викладач → курси, курс → уроки, курс → записи, запис → прогрес), вкладені дані в `GET /api/courses/{id}`;
- виявлено N+1 у списку курсів (62 SQL-запити на сторінку з 20 курсів) і усунуто проєкцією (2 запити); `Include` / `AsSplitQuery` там, де потрібні сутності;
- пагінація, фільтрація, сортування для `/api/courses`;
- DataAnnotations + `IValidatableObject`, глобальний `ExceptionHandlingMiddleware` → Problem Details, коди 400/404/409/422/500.
