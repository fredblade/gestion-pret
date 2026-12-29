-- Analyses on the application database (PostgreSQL).
-- docker compose exec -T db psql -U gestionpret -d gestionpret < docs/sql/analyses.sql

\echo '1. Approval rate and amounts by product'
SELECT "Product" AS product,
       count(*) FILTER (WHERE "Status" IN ('Approved', 'Refused')) AS decided,
       round(100.0 * count(*) FILTER (WHERE "Status" = 'Approved')
             / nullif(count(*) FILTER (WHERE "Status" IN ('Approved', 'Refused')), 0), 1) AS approval_pct,
       round(avg("Amount") FILTER (WHERE "Status" = 'Approved'), 0) AS avg_approved_amount
FROM loan_applications
GROUP BY "Product"
ORDER BY "Product";

\echo '2. Is the score consistent with the decisions? Approval rate by score band'
WITH scored AS (
    SELECT ("Evaluation" ->> 'score')::int AS score, "Status" AS status, "IsOverride" AS is_override
    FROM loan_applications
    WHERE "Status" IN ('Approved', 'Refused')
)
SELECT width_bucket(score, 0, 101, 5) * 20 - 20 AS score_from,
       count(*) AS decided,
       round(100.0 * count(*) FILTER (WHERE status = 'Approved') / count(*), 1) AS approval_pct,
       count(*) FILTER (WHERE is_override) AS overrides
FROM scored
GROUP BY 1
ORDER BY 1;

\echo '3. Which rule costs the most points?'
SELECT rule ->> 'code' AS rule,
       round(100.0 * sum((rule ->> 'points')::int) / sum((rule ->> 'maxPoints')::int), 1) AS points_obtained_pct,
       count(*) FILTER (WHERE (rule ->> 'knockout')::boolean) AS knockouts
FROM loan_applications, jsonb_array_elements("Evaluation" -> 'rules') AS rule
GROUP BY 1
ORDER BY 2;

\echo '4. Where do files wait? Median hours between workflow steps'
WITH steps AS (
    SELECT "StreamId", "Action", "At",
           lag("At") OVER (PARTITION BY "StreamId" ORDER BY "Sequence") AS previous_at
    FROM audit_entries
)
SELECT "Action" AS step,
       count(*) AS files,
       round((percentile_cont(0.5) WITHIN GROUP (ORDER BY extract(epoch FROM "At" - previous_at)) / 3600)::numeric, 1)
           AS median_hours_since_previous_step
FROM steps
WHERE previous_at IS NOT NULL AND "Action" IN ('submitted', 'review_started', 'recommended', 'approved', 'refused')
GROUP BY "Action"
ORDER BY 3 DESC;
