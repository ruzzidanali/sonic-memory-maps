BEGIN;

REVOKE ALL PRIVILEGES
ON TABLE public.memory_likes, public.memory_reports
FROM anon, authenticated;

COMMIT;
