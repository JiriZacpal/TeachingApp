-- Apply only to desktop SQLite after shared schema.
PRAGMA foreign_keys=ON;
CREATE TABLE local_settings (key TEXT PRIMARY KEY NOT NULL, value TEXT NOT NULL);
CREATE TABLE local_course_paths (edition_id TEXT PRIMARY KEY NOT NULL REFERENCES course_editions(id), relative_path TEXT NOT NULL);
CREATE TABLE local_material_paths (material_id TEXT PRIMARY KEY NOT NULL REFERENCES materials(id), relative_path TEXT NOT NULL);
CREATE TABLE sync_outbox (operation_id TEXT PRIMARY KEY NOT NULL, entity_type TEXT NOT NULL, entity_id TEXT NOT NULL, base_version INTEGER, payload_json TEXT NOT NULL CHECK(json_valid(payload_json)), status TEXT NOT NULL DEFAULT 'pending' CHECK(status IN ('pending','conflict','failed')), attempts INTEGER NOT NULL DEFAULT 0, last_error TEXT, created_at TEXT NOT NULL DEFAULT CURRENT_TIMESTAMP);
CREATE TABLE sync_state (key TEXT PRIMARY KEY NOT NULL, value TEXT NOT NULL);
