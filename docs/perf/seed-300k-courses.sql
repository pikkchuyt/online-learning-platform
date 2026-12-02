-- Відтворюваний набір даних для аналізу продуктивності (етап 4).
-- 300 000 курсів, 8 категорій, ~70 % опубліковані, дати за останні ~3 роки.
SELECT setseed(0.42);

INSERT INTO courses ("Id", "Title", "Description", "Category", "IsPublished", "TeacherId", "CreatedAt")
SELECT gen_random_uuid(),
       'Perf course #' || g,
       'Generated for EXPLAIN ANALYZE',
       (ARRAY['programming','databases','design','math','languages','music','business','science'])[1 + (g % 8)],
       random() < 0.7,
       '22222222-2222-2222-2222-222222222222',
       now() - (random() * interval '1100 days')
FROM generate_series(1, 300000) AS g;

ANALYZE courses;
