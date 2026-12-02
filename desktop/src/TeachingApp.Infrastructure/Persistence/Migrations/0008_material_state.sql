CREATE TABLE local_material_state (
 material_id TEXT PRIMARY KEY NOT NULL REFERENCES materials(id),
 removed INTEGER NOT NULL DEFAULT 0 CHECK(removed IN (0,1)),
 is_solution INTEGER NOT NULL DEFAULT 0 CHECK(is_solution IN (0,1))
);
CREATE TRIGGER solution_no_publish_metadata_insert BEFORE INSERT ON local_material_metadata
WHEN NEW.publish_requested=1 AND EXISTS(SELECT 1 FROM local_material_state WHERE material_id=NEW.material_id AND is_solution=1)
BEGIN SELECT RAISE(ABORT,'solution cannot request publication'); END;
CREATE TRIGGER solution_no_publish_metadata_update BEFORE UPDATE OF publish_requested ON local_material_metadata
WHEN NEW.publish_requested=1 AND EXISTS(SELECT 1 FROM local_material_state WHERE material_id=NEW.material_id AND is_solution=1)
BEGIN SELECT RAISE(ABORT,'solution cannot request publication'); END;
CREATE TRIGGER solution_no_publish_state_insert BEFORE INSERT ON local_material_state
WHEN NEW.is_solution=1 AND EXISTS(SELECT 1 FROM local_material_metadata WHERE material_id=NEW.material_id AND publish_requested=1)
BEGIN SELECT RAISE(ABORT,'solution cannot request publication'); END;
CREATE TRIGGER solution_no_publish_state_update BEFORE UPDATE OF is_solution ON local_material_state
WHEN NEW.is_solution=1 AND EXISTS(SELECT 1 FROM local_material_metadata WHERE material_id=NEW.material_id AND publish_requested=1)
BEGIN SELECT RAISE(ABORT,'solution cannot request publication'); END;
