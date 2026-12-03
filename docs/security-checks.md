# Етап 6 — ручна перевірка захисту API

Запуск: `dotnet run --launch-profile http` (Development, http://localhost:5080), демо-користувачі з паролем `Passw0rd!`.
Нижче — реальний вивід `curl` з локального запуску.

## Авторизація (401 / 403 / власник ресурсу)

```text
### 1. /api/admin/users: анонім / студент / викладач / адмін
anonymous: 401
student:   403
teacher:   403
admin:     200

### 2. Тіло 401 і 403 (Problem Details)
HTTP/1.1 401 Unauthorized
{"type":"https://tools.ietf.org/html/rfc9110#section-15.5.2","title":"Unauthorized","status":401,"traceId":"00-60022f96ac3b2c77f926ef35ab1166f1-2c06b76b90f9e8e0-00"}HTTP/1.1 403 Forbidden
{"type":"https://tools.ietf.org/html/rfc9110#section-15.5.4","title":"Forbidden","status":403,"traceId":"00-bd82cc624791b46245738c72bdcc94c5-3625217167e39ade-00"}
### 3. Права ролей
S: ["enrollments.create"]
T: ["courses.create","courses.manage.own"]
A: ["courses.create","courses.manage.any","progress.read.any","users.manage"]

### 4. Студент не може створити курс (403)
HTTP/1.1 403 Forbidden

### 5. Перевірка власника: teacher2 редагує курс teacher
created by teacher: be083329-0482-416a-8bbf-200236df1c18
teacher2 PUT: 404
teacher2 DELETE: 404
student GET draft: 404
owner GET draft: 200
admin DELETE: 204
```

## CORS, заголовки, rate limiting, SQL-символи в пошуку

```text
### 6. teacher2 редагує ОПУБЛІКОВАНИЙ чужий курс
{'id': 'c69217ca-f11c-48b2-b4af-cff8b0a0531a', 'title': 'Курс №02', 'isPublished': True}
HTTP/1.1 403 Forbidden
{"type":"https://tools.ietf.org/html/rfc9110#section-15.5.4","title":"Forbidden","status":403,"detail":"Only the course teacher or an administrator can modify this course.","instance":"/api/courses/c69217ca-f11c-48b2-b4af-cff8b0a0531a","traceId":"00-8a23ba62f778956cb387edd6b8c83f61-0216c3fb2a521cb5-00"}
### 7. CORS preflight: дозволений origin
HTTP/1.1 204 No Content
Access-Control-Allow-Headers: Authorization,Content-Type
Access-Control-Allow-Methods: GET,POST,PUT,DELETE
Access-Control-Allow-Origin: http://localhost:5173
Access-Control-Max-Age: 600

### 8. CORS preflight: чужий origin (заголовків Allow-Origin немає)
HTTP/1.1 204 No Content
(no Access-Control-Allow-Origin)

### 9. Заголовки безпеки
X-Content-Type-Options: nosniff
X-Frame-Options: DENY
Referrer-Policy: no-referrer
Permissions-Policy: camera=(), microphone=(), geolocation=()
Cross-Origin-Opener-Policy: same-origin
Content-Security-Policy: default-src 'none'; frame-ancestors 'none'; sandbox

### 10. Rate limit на /api/auth/login (10 запитів за хвилину з однієї IP)
1:401 2:401 3:401 4:401 5:401 6:401 7:401 8:401 9:401 10:401 11:429 
HTTP/1.1 429 Too Many Requests
Retry-After: 60
{"type":"https://www.rfc-editor.org/rfc/rfc6585#section-4","title":"Too Many Requests","status":429,"detail":"Забагато спроб. Повторіть пізніше.","traceId":"00-be64ddccef05a0f27d8c0d49897246de-87b51af67874ae0b-00"}
### 11. SQL-інʼєкція / LIKE-шаблони в пошуку
search=%' OR 1=1--  → totalCount = 0
search=%  → totalCount = 0
```

У пункті 5 інший викладач отримує 404, бо курс ще чернетка і для нього не існує. У пункті 6 курс опублікований, тож він отримує 403.
