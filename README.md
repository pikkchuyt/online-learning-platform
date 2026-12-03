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

Сутності: `User` (ролі Student / Teacher / Admin), `Course`, `Lesson`, `Enrollment`, `LessonProgress` (Progress), `Quiz`, `QuizQuestion`, `LessonMaterial`, `Certificate`; службові — `BackgroundJob`, `RefreshToken`, `RevokedAccessToken`. Джерело діаграми — [`docs/er-diagram.mmd`](docs/er-diagram.mmd).

## Запуск з нуля

Потрібно: .NET 10 SDK, PostgreSQL 16 (локально або через Docker).

```bash
# 1. База даних (або власний PostgreSQL)
cp .env.example .env          # задайте POSTGRES_PASSWORD
docker compose up -d db

# 2. Інструменти (dotnet-ef фіксується в dotnet-tools.json)
dotnet tool restore

# 3. Рядок підключення — тільки поза репозиторієм:
#    локально через user-secrets (зберігається в профілі користувача, не в проєкті)
dotnet user-secrets set "ConnectionStrings:Default" "Host=localhost;Port=5432;Database=learnhub;Username=postgres;Password=<пароль>" --project src/LearnHub.Api
#    або змінною оточення (сервер / CI)
export ConnectionStrings__Default="Host=localhost;Port=5432;Database=learnhub;Username=postgres;Password=<пароль>"

#    ключ підпису JWT (≥ 32 байти) — так само лише поза репозиторієм
dotnet user-secrets set "Jwt:SigningKey" "$(openssl rand -base64 48)" --project src/LearnHub.Api

# 4. Міграції
dotnet ef database update --project src/LearnHub.Infrastructure --startup-project src/LearnHub.Api

# 5. Запуск
dotnet run --project src/LearnHub.Api --launch-profile http
curl http://localhost:5080/health
```

У середовищі Development застосунок під час старту сам застосовує міграції й додає демо-дані (3 користувачі, 1 курс із 2 уроками).

### Конфігурація та середовища

Джерела налаштувань (кожне наступне перекриває попереднє): `appsettings.json` → `appsettings.{Environment}.json` → user-secrets (лише Development) → змінні оточення → аргументи командного рядка. У репозиторії немає жодного пароля: `appsettings.json` містить порожню заглушку, а відсутній рядок підключення зупиняє запуск зі зрозумілим повідомленням. Опції (`FileStorage`, `Certificates`, `VideoMetadata`) перевіряються під час старту (`ValidateOnStart`).

| Середовище | Особливості |
|---|---|
| Development | Swagger, міграції й демо-дані на старті, SQL у журналі, секрети з user-secrets |
| Testing | для інтеграційних тестів, без демо-даних |
| Production | `appsettings.Production.json`: менше логів, обмежений `AllowedHosts`, файли в `/var/lib/learnhub`, без Swagger; усі секрети — змінними оточення |

### Змінні оточення

| Змінна | Призначення |
|---|---|
| `ConnectionStrings__Default` | рядок підключення до PostgreSQL |
| `ASPNETCORE_ENVIRONMENT` | `Development` / `Testing` / `Production` |
| `FileStorage__RootPath` | каталог для файлів матеріалів (типово `storage/materials`) |
| `FileStorage__MaxFileSizeMb` | ліміт розміру файла, МБ (типово 50) |
| `Jwt__SigningKey` | **секрет** підпису JWT (HMAC-SHA256, ≥ 32 байти); без нього застосунок не стартує |
| `Jwt__Issuer`, `Jwt__Audience` | видавець і аудиторія токенів |
| `Jwt__AccessTokenMinutes`, `Jwt__RefreshTokenDays` | строк дії access (15 хв) і refresh (7 днів) токенів |
| `Certificates__RenderDelaySeconds` | штучна тривалість генерації сертифіката (демо фонової задачі) |
| `VideoMetadata__YouTubeOEmbedUrl`, `VideoMetadata__VimeoOEmbedUrl` | адреси oEmbed API відео-хостингів |
| `VideoMetadata__AttemptTimeoutSeconds`, `VideoMetadata__TotalTimeoutSeconds`, `VideoMetadata__CacheMinutes` | тайм-аути та час кешування |
| `TEST_DB_CONNECTION` | (лише тести) PostgreSQL для тимчасових тестових баз |

### Документація API

Swagger UI: <http://localhost:5080/swagger> (у середовищах Development і Testing), специфікація OpenAPI — `/swagger/v1/swagger.json`. Описи endpoint-ів беруться з XML-коментарів контролерів, коди відповідей — з `[ProducesResponseType]`.

### Інтеграційні тести

`tests/LearnHub.Tests`: xUnit + `WebApplicationFactory<Program>` (запит → відповідь → перевірка стану БД). Тести ніколи не торкаються робочої БД:

```bash
# варіант 1: Docker є — Testcontainers сам підніме postgres:16-alpine
dotnet test

# варіант 2: без Docker — тимчасова база на наявному PostgreSQL (створюється і видаляється автоматично)
export TEST_DB_CONNECTION="Host=localhost;Port=5432;Database=postgres;Username=postgres;Password=<пароль>"
dotnet test
```

### Перевірка коду

```bash
dotnet build            # analyzers + code style, попередження зупиняють збірку
dotnet format --verify-no-changes
```

## Автентифікація

1. `POST /api/auth/register` — реєстрація (завжди роль Student), пароль 8–72 символи з літерою й цифрою, зберігається як bcrypt-хеш (work factor 12).
2. `POST /api/auth/login` → `accessToken` (JWT HS256, 15 хв: `sub`, `email`, `name`, `role`, `jti`, `iss`, `aud`, `exp`) + `refreshToken` (випадкові 64 байти; у БД — лише SHA-256).
3. Запити: заголовок `Authorization: Bearer <accessToken>`. Без токена захищені endpoint-и повертають `401`.
4. `POST /api/auth/refresh` — ротація: стара пара відкликається, видається нова. Повторне використання вже обміняного refresh-токена відкликає всю сесію.
5. `POST /api/auth/logout` — access token потрапляє в список відкликаних (за `jti`), refresh token і його сесія відкликаються.

Демо-користувачі (Development): `admin@learnhub.local`, `teacher@learnhub.local`, `student@learnhub.local`, пароль `Passw0rd!`.

Публічні (без токена): `GET /health`, `GET /api/courses`, `GET /api/courses/{id}`, `register`, `login`, `refresh`. Усе інше вимагає автентифікації (fallback-політика).

## Endpoints

| Метод | Шлях | Опис |
|---|---|---|
| GET | `/health` | стан застосунку й підключення до БД (200 / 503) |
| POST | `/api/auth/register`, `/api/auth/login`, `/api/auth/refresh` | реєстрація, вхід, оновлення токена |
| POST | `/api/auth/logout` | вихід і відкликання токенів |
| GET | `/api/auth/me` | профіль поточного користувача |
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
| GET / POST | `/api/lessons/{lessonId}/materials` | матеріали уроку / завантажити файл (multipart, поле `file`) |
| GET | `/api/materials/{id}/download` | отримати файл |
| DELETE | `/api/materials/{id}` | видалити матеріал |
| GET | `/api/lessons/{id}/video-info` | метадані відео уроку з YouTube / Vimeo (oEmbed), з кешем |
| POST | `/api/enrollments/{id}/certificate` | замовити сертифікат → `202 Accepted` + задача у фоні |
| GET | `/api/jobs/{id}` | стан фонової задачі |
| GET | `/api/certificates/{id}/download` | завантажити сертифікат |
| POST | `/api/quizzes/{id}/submit` | надіслати відповіді; складений тест зараховує урок |

### Формат помилок

Усі помилки повертаються як `application/problem+json` (RFC 7807 / RFC 9457) з `traceId`, без стеку викликів.

| Код | Коли |
|---|---|
| 400 | невалідне тіло / параметри (`ValidationProblemDetails` зі словником `errors`) |
| 401 | немає / недійсний / відкликаний токен, невірні облікові дані |
| 404 | ресурс не знайдено |
| 409 | конфлікт: повторний запис на курс, зайнятий порядковий номер уроку, видалення курсу зі студентами |
| 413 | файл більший за ліміт |
| 415 | непідтримуваний тип файла або вміст не відповідає розширенню |
| 503 | зовнішній сервіс (відео-хостинг) недоступний або не відповів вчасно |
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

### Етап 3 — документування, тестування, файли
- OpenAPI (Swashbuckle) + Swagger UI, описи з XML-коментарів, коди відповідей і схеми Problem Details;
- 18 інтеграційних тестів (курси, записи, прогрес, файли, health) з окремою тестовою БД: Testcontainers або тимчасова база;
- матеріали уроків: завантаження PDF/MP4/PNG/JPEG з перевіркою розширення, сигнатури вмісту й розміру, випадкові імена на диску, віддача файла з правильним Content-Type;
- виправлено: `[Produces("application/json")]` перезаписував тип помилок валідації на `application/json` замість `application/problem+json` (знайдено тестом).

### Етап 4 — фонові задачі, зовнішні інтеграції, оптимізація
- конфігурація за середовищами (Development / Testing / Production), секрети через user-secrets і змінні оточення, перевірка опцій на старті;
- фонова генерація сертифіката: `202 Accepted` за ~0.1 с, задача в `Channel<T>` + `BackgroundService`, стан у таблиці `background_jobs`, відновлення незавершених задач після перезапуску;
- зовнішній REST API (oEmbed YouTube/Vimeo): typed `HttpClient`, тайм-аут спроби 3 с і загальний 8 с, 2 повтори з експоненційною затримкою, 503 Problem Details при збої, `IMemoryCache` на 60 хв;
- оптимізація: на 300 000 курсів план із Seq Scan замінено на Index Scan складеним індексом `IX_courses_catalog` — 20.4 → 0.49 мс у БД, 42 → 8.3 мс на HTTP (деталі в [`docs/perf`](docs/perf/README.md));
- `tools/oembed_stub.py` — локальна заглушка oEmbed для демонстрації тайм-аутів і збоїв.

### Етап 5 — автентифікація JWT
- реєстрація й вхід, паролі — bcrypt (work factor 12), однакова відповідь і час для «немає email» / «невірний пароль»;
- JWT (HS256) з перевіркою підпису, алгоритму, issuer, audience і строку дії в `JwtBearer` middleware; fallback-політика робить усі endpoint-и захищеними за замовчуванням;
- пара access (15 хв) / refresh (7 днів) токенів, ротація refresh-токенів із виявленням повторного використання;
- logout відкликає і access token (denylist за `jti`), і refresh token; фонове очищення прострочених записів;
- ключ підпису — лише з user-secrets / змінних оточення, перевірка довжини на старті; Swagger UI з кнопкою Authorize;
- 32 тести, зокрема повний цикл «вхід → оновлення → вихід».
