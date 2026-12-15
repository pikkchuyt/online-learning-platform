# Керування секретами

## Що є секретом

| Секрет | Ключ конфігурації | Наслідок витоку |
|---|---|---|
| Пароль PostgreSQL | `ConnectionStrings:Default` | повний доступ до даних |
| Ключ підпису JWT | `Jwt:SigningKey` | можна підробити токен будь-якого користувача, зокрема адміністратора |
| Client secret OAuth-застосунку GitHub | `Authentication:GitHub:ClientSecret` | можна видавати себе за LearnHub перед GitHub |

Не секрети (можна тримати в `appsettings*.json`): `Authentication:GitHub:ClientId`, адреси endpoint-ів, ліміти, CORS-origin-и.

## Де зберігаються

| Середовище | Де | Як потрапляє в застосунок |
|---|---|---|
| Розробка | `dotnet user-secrets` (`~/.microsoft/usersecrets/<UserSecretsId>/secrets.json`, поза репозиторієм) | автоматично в `Development` |
| Тести | генеруються в коді тестів (`LearnHubApiFactory`), реальні значення не потрібні | `UseSetting` |
| Сервер / Docker | змінні оточення (`Jwt__SigningKey`, `Authentication__GitHub__ClientSecret`, …) з менеджера секретів платформи: Docker/Kubernetes secrets, Azure Key Vault, AWS Secrets Manager, GitHub Actions secrets | змінні оточення мають пріоритет над `appsettings.json` |

Правила:
- у `appsettings*.json` секретні ключі мають **порожні** значення, тож видно, що параметр існує, але значення в git немає. Це перевіряє тест `SecretsTests.ConfigFiles_ContainNoSecretValues`;
- `.env` у `.gitignore`, у репозиторії лише `.env.example` без значень;
- застосунок **не стартує** без ключа JWT довжиною ≥ 32 байти (`ValidateOnStart`), тож випадково запустити production з порожнім ключем не вийде;
- провайдер GitHub реєструється лише тоді, коли задано ClientId і ClientSecret. Без них `/api/auth/external/github` повертає 404;
- секрети не потрапляють у логи: `ExceptionHandlingMiddleware` не пише тіла запитів, `client_secret` передається лише сервер-сервер (POST на token endpoint), у браузер він не потрапляє ніколи (перевіряє тест `Challenge_RedirectsToGitHub_WithStateAndPkce`).

Налаштування локально:

```bash
cd src/LearnHub.Api
dotnet user-secrets set "ConnectionStrings:Default" "Host=localhost;Port=5432;Database=learnhub;Username=postgres;Password=<пароль>"
dotnet user-secrets set "Jwt:SigningKey" "$(openssl rand -base64 48)"
dotnet user-secrets set "Authentication:GitHub:ClientId" "<Client ID з GitHub>"
dotnet user-secrets set "Authentication:GitHub:ClientSecret" "<Client secret з GitHub>"
dotnet user-secrets list   # перевірити (виводить значення, тож не робіть цього на записі екрана)
```

## Ротація

Ротацію виконують за розкладом (наприклад, раз на 90 днів), а також **негайно**, якщо є підозра на витік: секрет потрапив у commit, лог, скріншот або до людини, яка пішла з команди.

### Ключ підпису JWT (без розлогінювання користувачів)

1. Згенерувати новий ключ: `openssl rand -base64 48`.
2. Поточний ключ перенести в `Jwt__PreviousSigningKeys__0`, новий записати в `Jwt__SigningKey`, перезапустити застосунок.
   Нові токени підписуються новим ключем, а вже видані (старим) ще приймаються.
3. Через час ≥ строку життя access-токена (15 хв) прибрати `Jwt__PreviousSigningKeys__0` і перезапустити.
   Refresh-токени від ключа JWT не залежать (це випадкові рядки, у БД зберігається їхній SHA-256), тому сесії не обриваються.

Якщо ключ **скомпрометовано**, крок 2 пропускають, тобто старий ключ одразу перестає прийматися. Усі access-токени стають недійсними, а користувачі отримують нові через `/api/auth/refresh`.
Поведінку перевіряє тест `SecretsTests.AfterKeyRotation_OldTokensWork_OnlyWhileOldKeyIsListed`.

### Client secret GitHub

GitHub дозволяє мати два активні client secret одночасно:
1. GitHub → Settings → Developer settings → OAuth Apps → LearnHub → **Generate a new client secret**.
2. Записати новий секрет у `Authentication__GitHub__ClientSecret`, перезапустити застосунок і перевірити вхід.
3. Видалити старий секрет у GitHub.

### Пароль бази даних

1. Створити нову роль або змінити пароль: `ALTER ROLE learnhub WITH PASSWORD '<новий>';` (за потреби на період переходу тримати дві ролі).
2. Оновити `ConnectionStrings__Default`, перезапустити застосунок, перевірити `GET /health`.
3. Видалити або заблокувати стару роль.

### Якщо секрет потрапив у git

Видалення з наступного commit-у **не допомагає**, бо секрет лишається в історії й у форках. Його треба вважати скомпрометованим і одразу провести ротацію (пункти вище), а вже потім чистити історію (`git filter-repo`).
