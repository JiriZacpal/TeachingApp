ALTER TABLE materials ADD COLUMN is_main INTEGER NOT NULL DEFAULT 0 CHECK(is_main IN (0,1) AND (is_main=0 OR kind='notebook'));
CREATE UNIQUE INDEX ux_material_main_notebook ON materials(lesson_id) WHERE is_main=1;
CREATE TRIGGER materials_no_self_source_insert BEFORE INSERT ON materials WHEN NEW.source_material_id=NEW.id BEGIN SELECT RAISE(ABORT,'material cannot be its own source'); END;
CREATE TRIGGER materials_no_self_source_update BEFORE UPDATE ON materials WHEN NEW.source_material_id=NEW.id BEGIN SELECT RAISE(ABORT,'material cannot be its own source'); END;
CREATE TABLE local_lesson_paths (
 lesson_id TEXT PRIMARY KEY NOT NULL REFERENCES lessons(id), relative_path TEXT NOT NULL CHECK(length(trim(relative_path))>0)
);
CREATE TABLE local_material_metadata (
 material_id TEXT PRIMARY KEY NOT NULL REFERENCES materials(id),
 availability TEXT NOT NULL DEFAULT 'unknown' CHECK(availability IN ('unknown','available','missing','inaccessible')),
 sha256 TEXT CHECK(sha256 IS NULL OR (length(sha256)=64 AND sha256 NOT GLOB '*[^0-9a-f]*')),
 checked_at TEXT,
 publish_requested INTEGER NOT NULL DEFAULT 0 CHECK(publish_requested IN (0,1))
);
INSERT INTO local_material_metadata(material_id) SELECT id FROM materials;
CREATE TABLE local_export_records (
 id TEXT PRIMARY KEY NOT NULL,
 material_id TEXT NOT NULL REFERENCES materials(id),
 revision_id TEXT,
 profile TEXT NOT NULL CHECK(length(trim(profile))>0),
 input_fingerprint TEXT NOT NULL CHECK(length(input_fingerprint)=64 AND input_fingerprint NOT GLOB '*[^0-9a-f]*'),
 result TEXT NOT NULL CHECK(result IN ('succeeded','failed','cancelled')),
 output_relative_path TEXT,
 completed_at TEXT NOT NULL,
 FOREIGN KEY(revision_id,material_id) REFERENCES material_revisions(id,material_id)
);
