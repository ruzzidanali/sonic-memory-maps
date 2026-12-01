-- Ensure the private audio bucket exists with the expected configuration.
INSERT INTO storage.buckets (
    id,
    name,
    public,
    file_size_limit,
    allowed_mime_types
)
VALUES (
    'memory-audio',
    'memory-audio',
    false,
    52428800,
    ARRAY[
        'audio/mp4',
        'audio/mpeg',
        'audio/aac',
        'audio/wav',
        'audio/ogg',
        'audio/webm'
    ]::text[]
)
ON CONFLICT (id)
DO UPDATE SET
    name = EXCLUDED.name,
    public = EXCLUDED.public,
    file_size_limit = EXCLUDED.file_size_limit,
    allowed_mime_types = EXCLUDED.allowed_mime_types;
