# Чек-лист захищеності LearnHub API

Перевірено 2026-12-03 на гілці `stage-7`. «Тест» означає автоматичний тест у `tests/LearnHub.Tests`, «вручну» означає вивід `curl` або браузера, зібраний під час підготовки етапу.

## OWASP API Security Top 10 (2023)

| # | Ризик | Стан | Як закрито | Перевірка |
|---|---|:-:|---|---|
| API1 | Broken Object Level Authorization | ✅ | перевірка власника в сервісах (`AccessRules`); власник береться з токена; чужі чернетки віддають 404 | `SecurityTests`, `EnrollmentsApiTests`, `MaterialsApiTests`, [`security-checks.md`](security-checks.md) |
| API2 | Broken Authentication | ✅ | bcrypt (12), JWT HS256 з перевіркою підпису/алгоритму/iss/aud/exp, 15 хв; refresh-ротація з виявленням повторного використання; logout відкликає токени; rate limiting; OAuth з PKCE і state | `AuthApiTests`, `ExternalAuthTests` |
| API3 | Broken Object Property Level Authorization (mass assignment, зайві дані) | ✅ | окремі DTO для запитів і відповідей; невідомі поля JSON дають 400 (`UnmappedMemberHandling.Disallow`); `role` / `teacherId` / `studentId` з тіла запиту не приймаються; хеші й секрети не потрапляють у відповіді | `InputValidationTests` |
| API4 | Unrestricted Resource Consumption | ✅ | ліміт тіла JSON 256 КБ, upload 60 МБ + перевірка розміру файла (50 МБ); глибина JSON ≤ 32; `pageSize` ≤ 100; rate limiting `/api/auth/*`; тайм-аути зовнішніх викликів | `InputValidationTests`, `MaterialsApiTests`, `SecurityTests` |
| API5 | Broken Function Level Authorization | ✅ | policy на кожен дозвіл, fallback-політика «лише автентифіковані»; адмін-endpoint-и вимагають `users.manage` | `SecurityTests.AdminEndpoint_Distinguishes401And403` |
| API6 | Unrestricted Access to Sensitive Business Flows | ✅ | запис на курс лише для студента й лише на опублікований курс; сертифікат лише власнику запису за умови 100% прогресу | `EnrollmentsApiTests`, `CertificatesApiTests` |
| API7 | Server Side Request Forgery | ✅ | oEmbed-клієнт ходить лише на адреси з конфігурації, URL відео з запиту передається як параметр і не стає адресою запиту | `OEmbedVideoClientTests` |
| API8 | Security Misconfiguration | ✅ | CORS лише для відомих origin-ів; HTTPS-редирект + HSTS; заголовки безпеки; Swagger вимкнено в Production; `AllowedHosts` у Production | `SecurityTests`, [`security-checks.md`](security-checks.md) |
| API9 | Improper Inventory Management | ✅ | одна версія API з повним описом у OpenAPI; README з таблицею endpoint-ів | `HealthTests.SwaggerDocument_IsServed_InTesting` |
| API10 | Unsafe Consumption of APIs | ✅ | відповіді GitHub і oEmbed розбираються з перевіркою полів; email від GitHub приймається лише як primary + verified; збої зовнішніх API дають 503 без деталей | `ExternalAuthTests.UnverifiedEmail_IsRejected_AndNoUserCreated`, `OEmbedVideoClientTests` |

## Вимоги етапу 7

| Вимога | Стан | Де |
|---|:-:|---|
| Вхід через зовнішнього провайдера, authorization code flow | ✅ | GitHub через `AddOAuth` (`ExternalAuthSetup`, `ExternalAuthController`), PKCE S256, state у зашифрованій cookie кореляції |
| Токени не потрапляють в URL | ✅ | фронтенд отримує одноразовий код (60 с), який обмінює на JWT через `POST /api/auth/external/exchange` |
| Захист від open redirect | ✅ | `returnUrl` лише з `Cors:AllowedOrigins` |
| Захист від захоплення акаунта через email | ✅ | зв'язок за незмінним id GitHub; існуючий акаунт прив'язується лише за **підтвердженим** email; роль не змінюється |
| Секрети поза кодом | ✅ | user-secrets / змінні оточення; порожні значення в `appsettings*.json` перевіряє тест |
| Підхід до зберігання й ротації | ✅ | [`secrets.md`](secrets.md); ротація JWT-ключа без розлогінювання (`Jwt:PreviousSigningKeys`) |
| Обмеження розміру запиту | ✅ | `RequestBodyLimitMiddleware` (Content-Length) + ліміт Kestrel для chunked; `[RequestSizeLimit]` на upload |
| Обмеження розміру файлів | ✅ | `FileStorage:MaxFileSizeMb`, перевірка сигнатури (етап 3) |
| Mass assignment | ✅ | DTO + заборона невідомих полів |
| Безпечна обробка помилок | ✅ | Problem Details без стеку й .NET-типів (`AllowInputFormatterExceptionMessages = false`); 500 лише з `traceId`; невдалий OAuth-callback дає 400 без деталей винятку |

## Ручні перевірки перед здачею

- [x] `dotnet build` без попереджень (`TreatWarningsAsErrors`), `dotnet format --verify-no-changes`
- [x] `dotnet test`: 69 тестів зелені
- [x] `git grep -iE "(password|secret|signingkey)\s*[=:]\s*\S{8,}"` у відстежуваних файлах нічого секретного не знаходить
- [x] повний вхід через GitHub-сумісний провайдер у браузері ([`tools/oauth-demo`](../tools/oauth-demo)), скасування входу повертає `?error=external_login_failed`
- [x] запити 300 КБ JSON і 60+ МБ файл отримують 413, chunked-запит теж обривається на ліміті

## Свідомо не зроблено (і чому)

- **Кілька інстансів**: одноразові коди обміну й кеш зараз у пам'яті (`IDistributedCache` → `AddDistributedMemoryCache`); для кількох інстансів досить підключити Redis без зміни коду. Ключі Data Protection (шифрують cookie кореляції OAuth) теж треба буде зберігати спільно.
- **Прив'язка GitHub до вже залогіненого акаунта з іншим email** не реалізована. Зараз прив'язка відбувається лише за збігом підтвердженого email.
