SELECT "c"."id" AS "customer_id", "c"."name", "c"."age" * 10 as "age", "c"."city"
FROM "public"."customers" AS "c"
WHERE "c"."age" < 30
ORDER BY "c"."id";