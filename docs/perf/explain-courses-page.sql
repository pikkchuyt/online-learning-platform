-- Запит, який EF Core генерує для
-- GET /api/courses?category=programming&isPublished=true&sortBy=createdAt&order=desc&page=1&pageSize=20
EXPLAIN (ANALYZE, BUFFERS)
SELECT c0."Id", c0."Title", c0."Category", c0."IsPublished", c0."TeacherId", u."FullName",
       (SELECT count(*)::int FROM lessons AS l WHERE c0."Id" = l."CourseId"),
       (SELECT count(*)::int FROM enrollments AS e WHERE c0."Id" = e."CourseId"),
       c0."CreatedAt"
FROM (
    SELECT c."Id", c."Category", c."CreatedAt", c."IsPublished", c."TeacherId", c."Title"
    FROM courses AS c
    WHERE c."Category" = 'programming' AND c."IsPublished" = TRUE
    ORDER BY c."CreatedAt" DESC, c."Id"
    LIMIT 20 OFFSET 0
) AS c0
INNER JOIN users AS u ON c0."TeacherId" = u."Id"
ORDER BY c0."CreatedAt" DESC, c0."Id";

EXPLAIN (ANALYZE, BUFFERS)
SELECT count(*)::int FROM courses AS c
WHERE c."Category" = 'programming' AND c."IsPublished" = TRUE;
