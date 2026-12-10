CREATE TABLE public.customer_document_profile (
    systemhaus_id uuid NOT NULL,
    customer_id uuid NOT NULL,
    technician text NOT NULL CHECK (char_length(technician) <= 160 AND technician COLLATE "C" !~ U&'[\0001-\001F\007F-\009F]'),
    project_title text NOT NULL CHECK (char_length(project_title) <= 200 AND project_title COLLATE "C" !~ U&'[\0001-\001F\007F-\009F]'),
    notes text NOT NULL CHECK (char_length(notes) <= 2000 AND notes COLLATE "C" !~ U&'[\0001-\0008\000B-\000C\000E-\001F\007F-\009F]'),
    logo_png bytea CHECK (
        octet_length(logo_png) BETWEEN 45 AND 131072 AND
        substring(logo_png FROM 1 FOR 8) = decode('89504e470d0a1a0a','hex')
    ),
    created_at timestamptz NOT NULL DEFAULT statement_timestamp(),
    updated_at timestamptz NOT NULL DEFAULT statement_timestamp(),
    CHECK (updated_at >= created_at),
    -- XLS-HTML excludes the final two scalar values of every Unicode plane.
    CHECK ((technician || project_title || notes) COLLATE "C" !~ U&'[\fffe\ffff\+01fffe\+01ffff\+02fffe\+02ffff\+03fffe\+03ffff\+04fffe\+04ffff\+05fffe\+05ffff\+06fffe\+06ffff\+07fffe\+07ffff\+08fffe\+08ffff\+09fffe\+09ffff\+0afffe\+0affff\+0bfffe\+0bffff\+0cfffe\+0cffff\+0dfffe\+0dffff\+0efffe\+0effff\+0ffffe\+0fffff\+10fffe\+10ffff]'),
    PRIMARY KEY (systemhaus_id, customer_id),
    FOREIGN KEY (systemhaus_id, customer_id) REFERENCES public.customer(systemhaus_id, id) ON DELETE CASCADE
);

-- A grant on ALL TABLES does not apply to a table created in a later migration.
-- Carry forward the native installation's existing runtime/backup access only.
-- Fresh provisioning and restored databases apply their ordinary role grants separately.
DO $$
DECLARE
    suffix text := substring(current_database() FROM '^rc_db_([a-f0-9]{32})$');
    subject text;
BEGIN
    IF suffix IS NULL OR current_user <> ('rc_owner_' || suffix) OR NOT EXISTS (
        SELECT FROM pg_database WHERE datname=current_database() AND pg_get_userbyid(datdba)=current_user
    ) THEN RETURN; END IF;
    subject := 'rc_runtime_' || suffix;
    IF EXISTS (SELECT FROM pg_roles WHERE rolname=subject AND NOT rolsuper AND NOT rolcreaterole AND NOT rolcreatedb) THEN
        IF has_table_privilege(subject,'public.customer','SELECT') AND has_table_privilege(subject,'public.customer','INSERT')
            AND has_table_privilege(subject,'public.customer','UPDATE') AND has_table_privilege(subject,'public.customer','DELETE') THEN
            EXECUTE format('GRANT SELECT, INSERT, UPDATE, DELETE ON public.customer_document_profile TO %I', subject);
        END IF;
    END IF;
    subject := 'rc_backup_' || suffix;
    IF EXISTS (SELECT FROM pg_roles WHERE rolname=subject AND NOT rolsuper AND NOT rolcreaterole AND NOT rolcreatedb) THEN
        IF has_table_privilege(subject,'public.customer','SELECT') THEN
            EXECUTE format('GRANT SELECT ON public.customer_document_profile TO %I', subject);
        END IF;
    END IF;
END $$;
