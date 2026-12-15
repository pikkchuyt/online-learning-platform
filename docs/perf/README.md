# Оптимізація запиту каталогу курсів (етап 4)

**Сценарій:** `GET /api/courses?category=programming&isPublished=true&sortBy=createdAt&order=desc&page=1&pageSize=20` — найчастіший запит каталогу.

**Дані:** 300 000 курсів (`seed-300k-courses.sql`), 8 категорій, ~70 % опубліковані.

**Як відтворити:**

```bash
psql "$DB" -f docs/perf/seed-300k-courses.sql
psql "$DB" -f docs/perf/explain-courses-page.sql
```

## До індексу

План сторінки: `Parallel Seq Scan on courses` → відкинуто 91 320 рядків на кожного з 3 воркерів → `top-N heapsort` за `CreatedAt DESC`.

| Метрика | Значення |
|---|---|
| Execution Time (сторінка) | 20.4 мс |
| Execution Time (COUNT) | 19.2 мс |
| Buffers (сторінка) | 5 027 |
| HTTP, 50 запитів | середнє 42.0 мс, p95 49.7 мс |

Вузьке місце: таблиця читається повністю, і всі ~26 000 відповідних рядків сортуються лише для того, щоб віддати 20.

## Рішення

Складений B-tree індекс у порядку `WHERE` + `ORDER BY` (міграція `AddCoursesCatalogIndex`):

```sql
CREATE INDEX "IX_courses_catalog" ON courses ("Category", "IsPublished", "CreatedAt" DESC, "Id");
```

`Id` в кінці — тай-брейкер сортування (`ORDER BY CreatedAt DESC, Id`), щоб пагінація була стабільною і план не потребував додаткового сортування.

## Після індексу

План сторінки: `Index Scan using IX_courses_catalog` + `Limit` — читаються лише перші 20 записів індексу, сортування немає. COUNT став `Index Only Scan`.

| Метрика | До | Після | Покращення |
|---|---|---|---|
| Execution Time (сторінка) | 20.4 мс | 0.49 мс | ~41× |
| Execution Time (COUNT) | 19.2 мс | 4.9 мс | ~4× |
| Buffers (сторінка) | 5 027 | 85 | ~59× менше |
| HTTP середнє / p95 | 42.0 / 49.7 мс | 8.3 / 10.0 мс | ~5× |

Повні плани: `explain-before.txt`, `explain-after.txt`.
