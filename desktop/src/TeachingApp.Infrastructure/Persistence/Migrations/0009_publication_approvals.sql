CREATE TABLE local_publication_approvals (
 material_id TEXT PRIMARY KEY NOT NULL REFERENCES materials(id),
 material_sha256 TEXT NOT NULL CHECK(length(material_sha256)=64),
 source_sha256 TEXT,
 approved_at TEXT NOT NULL
);
CREATE TABLE local_export_output_hashes (
 export_id TEXT PRIMARY KEY NOT NULL REFERENCES local_export_records(id),
 sha256 TEXT NOT NULL CHECK(length(sha256)=64)
);
