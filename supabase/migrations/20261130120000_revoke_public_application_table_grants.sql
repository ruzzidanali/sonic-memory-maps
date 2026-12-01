BEGIN;

REVOKE ALL PRIVILEGES
ON TABLE public.profiles, public.memories, public.friendships
FROM anon, authenticated;

ALTER DEFAULT PRIVILEGES
FOR ROLE postgres
IN SCHEMA public
REVOKE ALL PRIVILEGES ON TABLES
FROM anon, authenticated;

COMMIT;
