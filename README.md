# LearnHub — платформа онлайн-навчання

Наскрізний проєкт дисципліни ОК20 «Розробка клієнт-серверних застосунків» (семестр 7, варіант 4 — «Платформа онлайн-навчання»).

Викладачі створюють курси й уроки, студенти записуються на курси, проходять уроки й тести, а система відстежує їхній прогрес.

## Здача етапів

Кожен етап виконано в окремій гілці `stage-N` і злито в `main` через pull request. Опис PR містить перелік зробленого на етапі, звіт лежить у [`docs/reports`](docs/reports).

| Етап | Тема | Бали | Гілка | PR | Звіт |
|---|---|---|---|---|---|
| 1 | Ініціалізація проєкту, модель даних, міграції | 12 | [`stage-1`](https://github.com/pikkchuyt/online-learning-platform/tree/stage-1) | [#9](https://github.com/pikkchuyt/online-learning-platform/pull/9) | [PDF](docs/reports/Звіт_етап_1.pdf) |
| 2 | CRUD, зв'язки, N+1, обробка помилок | 13 | [`stage-2`](https://github.com/pikkchuyt/online-learning-platform/tree/stage-2) | [#10](https://github.com/pikkchuyt/online-learning-platform/pull/10) | [PDF](docs/reports/Звіт_етап_2.pdf) |
| 3 | OpenAPI, інтеграційні тести, файли | 14 | [`stage-3`](https://github.com/pikkchuyt/online-learning-platform/tree/stage-3) | [#11](https://github.com/pikkchuyt/online-learning-platform/pull/11) | [PDF](docs/reports/Звіт_етап_3.pdf) |
| 4 | Фонові задачі, зовнішній API, оптимізація | 15 | [`stage-4`](https://github.com/pikkchuyt/online-learning-platform/tree/stage-4) | [#12](https://github.com/pikkchuyt/online-learning-platform/pull/12) | [PDF](docs/reports/Звіт_етап_4.pdf) |
| 5 | Автентифікація JWT | 17 | [`stage-5`](https://github.com/pikkchuyt/online-learning-platform/tree/stage-5) | [#13](https://github.com/pikkchuyt/online-learning-platform/pull/13) | [PDF](docs/reports/Звіт_етап_5.pdf) |
| 6 | Авторизація, захист від типових атак | 17 | [`stage-6`](https://github.com/pikkchuyt/online-learning-platform/tree/stage-6) | [#14](https://github.com/pikkchuyt/online-learning-platform/pull/14) | [PDF](docs/reports/Звіт_етап_6.pdf) |
| 7 | OAuth, секрети, валідація | 12 | [`stage-7`](https://github.com/pikkchuyt/online-learning-platform/tree/stage-7) | [#15](https://github.com/pikkchuyt/online-learning-platform/pull/15) | [PDF](docs/reports/Звіт_етап_7.pdf) |

`main` — фінальна версія (усі етапи + підготовка до здачі). CI (GitHub Actions) на кожен push і PR збирає проєкт з аналізаторами, перевіряє форматування і проганяє інтеграційні тести з PostgreSQL.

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
docs/                      ER-діаграма, звіти етапів (docs/reports), оптимізація (docs/perf), безпека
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
| `Jwt__PreviousSigningKeys__0`, … | попередні ключі JWT, які ще приймаються під час ротації ([`docs/secrets.md`](docs/secrets.md)) |
| `Authentication__GitHub__ClientId`, `Authentication__GitHub__ClientSecret` | **секрет** OAuth-застосунку GitHub; без них вхід через GitHub вимкнено |
| `RequestLimits__MaxBodyKb` | ліміт тіла JSON-запиту, КБ (типово 256; upload файлів має власний ліміт) |
| `Cors__AllowedOrigins__0`, `__1`, … | точні origin-и фронтенду, яким дозволено CORS (у Production — обов'язково) |
| `RateLimiting__AuthPermitPerMinute` | ліміт спроб входу / refresh з однієї IP за хвилину (типово 10) |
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

Покриття коду (coverlet; міграції, згенерований код і демо-дані не враховуються):

```bash
dotnet test --settings coverage.runsettings
# звіт: tests/LearnHub.Tests/TestResults/<guid>/coverage.cobertura.xml (line-rate)
```

Станом на фінальну версію: 81 тест, покриття рядків ≈ 91 %, гілок ≈ 69 %.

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

Публічні (без токена): `GET /health`, `GET /api/courses`, `GET /api/courses/{id}`, `register`, `login`, `refresh`, `/api/auth/external/*`. Усе інше вимагає автентифікації (fallback-політика).

## Вхід через GitHub (OAuth 2.0)

Authorization code flow + PKCE через вбудований обробник `AddOAuth` ASP.NET Core:

```
Фронтенд ──GET /api/auth/external/github?returnUrl=…──▶ API ──302──▶ github.com/login/oauth/authorize
                                                                       (client_id, state, code_challenge)
Користувач натискає «Authorize» ──▶ GitHub ──302 ?code&state──▶ /api/auth/external/github/callback
API (сервер-сервер): code + code_verifier + client_secret ──▶ access token GitHub ──▶ /user, /user/emails
API знаходить / створює користувача ──302──▶ returnUrl?code=<одноразовий код, 60 с>
Фронтенд ──POST /api/auth/external/exchange {code}──▶ accessToken + refreshToken LearnHub
```

- користувача ідентифікує незмінний id GitHub. Новий користувач отримує роль Student без пароля; існуючий акаунт прив'язується лише за **підтвердженим** email, роль при цьому не змінюється;
- `client_secret` використовується лише сервер-сервер. JWT не потрапляє в URL, фронтенд отримує одноразовий код;
- `returnUrl` дозволено лише на origin-и з `Cors:AllowedOrigins` (захист від open redirect); підроблений `state` дає 400.

**Налаштування зі справжнім GitHub.** GitHub → Settings → Developer settings → OAuth Apps → New OAuth App:
Homepage URL `http://localhost:5173`, Authorization callback URL `http://localhost:5080/api/auth/external/github/callback`. Далі:

```bash
cd src/LearnHub.Api
dotnet user-secrets set "Authentication:GitHub:ClientId" "<Client ID>"
dotnet user-secrets set "Authentication:GitHub:ClientSecret" "<Client secret>"
```

**Демо без інтернету** (локальна заглушка з API GitHub, яка перевіряє client_secret і PKCE, плюс мінімальний фронтенд):

```bash
python3 tools/oauth-demo/github_stub.py "<той самий client secret>"        # :5098
python3 -m http.server 5173 -d tools/oauth-demo -b 127.0.0.1                  # :5173
Authentication__GitHub__ClientId=demo-client-id \
Authentication__GitHub__AuthorizationEndpoint=http://localhost:5098/login/oauth/authorize \
Authentication__GitHub__TokenEndpoint=http://localhost:5098/login/oauth/access_token \
Authentication__GitHub__UserInformationEndpoint=http://localhost:5098/user \
Authentication__GitHub__UserEmailsEndpoint=http://localhost:5098/user/emails \
dotnet run --project src/LearnHub.Api --launch-profile http
# відкрити http://localhost:5173/callback.html → «Увійти через GitHub»
```

Секрети, їх зберігання й ротація: [`docs/secrets.md`](docs/secrets.md). Чек-лист захищеності: [`docs/security-checklist.md`](docs/security-checklist.md).

## Авторизація та безпека

### Ролі й дозволи

Перевірка відбувається у два кроки: **policy** на endpoint-і перевіряє, чи має роль право на дію, а **сервіс** перевіряє, чи має користувач доступ саме до цього ресурсу (чи він власник курсу або запису).

| Дозвіл | Student | Teacher | Admin | Що дає |
|---|:-:|:-:|:-:|---|
| `enrollments.create` | ✓ | | | записатися на курс, проходити уроки й тести, замовити сертифікат |
| `courses.create` | | ✓ | ✓ | створювати курси, уроки, тести, матеріали |
| `courses.manage.own` | | ✓ | | змінювати/видаляти **лише власні** курси і їхній вміст, бачити записи на свої курси |
| `courses.manage.any` | | | ✓ | керувати будь-яким курсом |
| `progress.read.any` | | | ✓ | бачити прогрес будь-якого студента |
| `users.manage` | | | ✓ | `GET /api/admin/users`, зміна ролі (`PUT /api/admin/users/{id}/role`) |

`GET /api/auth/me/permissions` повертає дозволи поточного користувача (наприклад, щоб фронтенд показував лише доступні кнопки).

- **401** означає «не відомо, хто ви»: токена немає, він недійсний, прострочений або відкликаний.
- **403** означає «відомо, хто ви, але дія заборонена»: роль без потрібного дозволу або спроба змінити чужий курс.
- **404 замість 403** для чернеток: неопублікований курс бачать лише його автор і адміністратор, тож інші не можуть навіть дізнатися, що він існує.
- Власника курсу й запису на курс визначає токен (`sub`), а не тіло запиту: поля `teacherId` / `studentId` прибрано з запитів, тож видати себе за іншого користувача неможливо.
- Зміна ролі відкликає всі refresh-токени користувача, а адміністратор не може змінити роль сам собі.

### CSRF

API не використовує cookie для автентифікації: токен передається лише в заголовку `Authorization`, який браузер не додає до запиту з чужого сайту автоматично. Тому класична CSRF-атака неможлива і анти-CSRF токени не потрібні. Якщо в майбутньому токен перенесуть у cookie, потрібно буде додати `SameSite=Strict` та antiforgery-токен.

### CORS

Політика `Frontend` дозволяє лише origin-и зі списку `Cors:AllowedOrigins` (у Development це `http://localhost:5173` і `http://localhost:3000`), методи `GET/POST/PUT/DELETE` і заголовки `Authorization`, `Content-Type`. Символ `*` і `AllowCredentials` не використовуються. Для чужого origin браузер не отримує `Access-Control-Allow-Origin` і блокує відповідь.

### HTTPS

- `UseHttpsRedirection` перенаправляє HTTP на HTTPS. У Production також вмикається HSTS (`max-age` 365 днів, `includeSubDomains`).
- За reverse proxy (nginx, ingress) `UseForwardedHeaders` враховує `X-Forwarded-Proto` / `X-Forwarded-For`, тож редирект і HSTS бачать справжню схему, а rate limiting бачить IP клієнта.

### Інші заходи

| Загроза | Захист |
|---|---|
| Перебір паролів | rate limiting на всі `/api/auth/*` (вхід, реєстрація, refresh, logout): 10 запитів за хвилину з однієї IP, далі `429` з `Retry-After` |
| XSS / clickjacking | API повертає лише JSON і файли; заголовки `Content-Security-Policy: default-src 'none'`, `X-Content-Type-Options: nosniff`, `X-Frame-Options: DENY`, `Referrer-Policy: no-referrer`; файли віддаються як `attachment` |
| SQL-інʼєкції | лише параметризовані запити EF Core; у пошуку екрануються `%` і `_`, тож рядок `%' OR 1=1--` шукається як звичайний текст |
| Витік деталей | 500 без стеку викликів, лише `traceId`; помилки розбору JSON без .NET-типів і повідомлень серіалізатора |
| Mass assignment | окремі DTO; невідомі поля JSON (`role`, `teacherId`, `id`, …) дають 400, а не мовчки ігноруються |
| Великі запити | тіло JSON ≤ 256 КБ, upload ≤ 60 МБ (файл ≤ 50 МБ), глибина JSON ≤ 32, `pageSize` ≤ 100 → `413` |

Перевірка вручну: [`docs/security-checks.md`](docs/security-checks.md).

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
| GET / POST | `/api/courses/{courseId}/enrollments` | записи на курс (викладач курсу, адмін) / записатися поточному студенту |
| GET | `/api/me/enrollments` | мої записи на курси |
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
| GET | `/api/auth/me/permissions` | дозволи поточного користувача |
| GET | `/api/auth/external/providers` | налаштовані зовнішні провайдери |
| GET | `/api/auth/external/{provider}?returnUrl=` | почати вхід через провайдера (302) |
| POST | `/api/auth/external/exchange` | обміняти одноразовий код на токени |
| GET | `/api/admin/users` | список користувачів (адмін) |
| PUT | `/api/admin/users/{id}/role` | змінити роль користувача (адмін) |

### Формат помилок

Усі помилки повертаються як `application/problem+json` (RFC 7807 / RFC 9457) з `traceId`, без стеку викликів.

| Код | Коли |
|---|---|
| 400 | невалідне тіло / параметри / невідомі поля (`ValidationProblemDetails` зі словником `errors`) |
| 401 | немає / недійсний / відкликаний токен, невірні облікові дані |
| 403 | роль не має потрібного дозволу або ресурс належить іншому користувачу |
| 404 | ресурс не знайдено |
| 409 | конфлікт: повторний запис на курс, зайнятий порядковий номер уроку, видалення курсу зі студентами |
| 413 | файл або тіло запиту більше за ліміт |
| 415 | непідтримуваний тип файла або вміст не відповідає розширенню |
| 503 | зовнішній сервіс (відео-хостинг) недоступний або не відповів вчасно |
| 422 | порушено бізнес-правило: запис на неопублікований курс, урок з іншого курсу, публікація курсу без уроків |
| 429 | перевищено ліміт спроб входу (заголовок `Retry-After`) |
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

### Етап 6 — авторизація та захист API
- RBAC на основі дозволів: ролі Student / Teacher / Admin перетворюються на набір дозволів, policy на кожному endpoint-і, окремий `PermissionAuthorizationHandler`;
- перевірка власника ресурсу в сервісах (курси, уроки, тести, матеріали, записи, сертифікати); чернетки чужих курсів повертають 404;
- власник береться з токена: прибрано `teacherId` / `studentId` з тіл запитів, додано `GET /api/me/enrollments`;
- адміністрування користувачів (`/api/admin/users`), зміна ролі з відкликанням сесій;
- чітке розмежування 401 / 403 у форматі Problem Details;
- CORS лише для відомих фронтендів, HTTPS-редирект + HSTS, forwarded headers, заголовки безпеки;
- rate limiting на автентифікацію (429 + `Retry-After`), екранування `%`/`_` у пошуку;
- 48 тестів (було 32): нові перевіряють 401/403, права ролей, власника ресурсу, CORS, заголовки, ліміт спроб і пошук із SQL-символами.

### Етап 7 — OAuth, секрети, валідація
- вхід через GitHub за схемою authorization code flow + PKCE (`AddOAuth`), таблиця `external_logins`, одноразовий код обміну замість токена в URL, захист від open redirect і захоплення акаунта через непідтверджений email;
- секрети лише в user-secrets / змінних оточення, тест перевіряє, що в `appsettings*.json` їх немає; ротація ключа JWT без розлогінювання (`Jwt:PreviousSigningKeys`); процедури ротації в [`docs/secrets.md`](docs/secrets.md);
- обмеження розміру тіла запиту (256 КБ JSON, 60 МБ upload, також для chunked), глибини JSON;
- mass assignment: невідомі поля JSON дають 400; помилки розбору без внутрішніх деталей; невдалий OAuth-callback дає 400 замість 500 (знайдено тестом);
- [`docs/security-checklist.md`](docs/security-checklist.md) за OWASP API Top 10; 69 тестів.

### Підготовка до здачі
- інтеграційні тести для уроків (CRUD, конфлікт порядкового номера, чужий курс, валідація) і тестів-квізів (створення без правильних відповідей у відповіді, 422, 403, зарахування уроку за складений тест, видалення) — 81 тест;
- вимірювання покриття `coverage.runsettings` (рядки ≈ 91 %);
- звіти етапів у `docs/reports`, таблиця здачі на початку README, CI на GitHub Actions;
- `Microsoft.Bcl.Cryptography` піднято до 10.0.16: транзитивна 10.0.2 отримала advisory GHSA-jhxf-6qff-p2jg, і через `TreatWarningsAsErrors` збірка з нуля переставала проходити.
