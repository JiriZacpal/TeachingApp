-- Match .NET whitespace trimming for names and optional external identifiers.
-- Validate existing rows before adding constraints; the initializer runs this migration in a transaction.
CREATE TABLE course_validation_0005_preflight (valid INTEGER NOT NULL CHECK(valid = 1));
INSERT INTO course_validation_0005_preflight
SELECT 0 FROM courses WHERE
 length(trim(name, char(9,10,11,12,13,32,133,160,5760,8192,8193,8194,8195,8196,8197,8198,8199,8200,8201,8202,8232,8233,8239,8287,12288))) = 0
 OR instr(name,char(0)) > 0 OR instr(department,char(0)) > 0 OR instr(code,char(0)) > 0
 OR (stag_id IS NOT NULL AND (instr(stag_id,char(0)) > 0 OR length(trim(stag_id, char(9,10,11,12,13,32,133,160,5760,8192,8193,8194,8195,8196,8197,8198,8199,8200,8201,8202,8232,8233,8239,8287,12288))) = 0));
INSERT INTO course_validation_0005_preflight SELECT 0 FROM course_editions WHERE instr(name,char(0)) > 0 OR length(trim(name, char(9,10,11,12,13,32,133,160,5760,8192,8193,8194,8195,8196,8197,8198,8199,8200,8201,8202,8232,8233,8239,8287,12288))) = 0;
DROP TABLE course_validation_0005_preflight;
CREATE UNIQUE INDEX ux_courses_stag_whitespace ON courses(trim(stag_id, char(9,10,11,12,13,32,133,160,5760,8192,8193,8194,8195,8196,8197,8198,8199,8200,8201,8202,8232,8233,8239,8287,12288))) WHERE stag_id IS NOT NULL;
CREATE TRIGGER course_validation_0005_insert BEFORE INSERT ON courses BEGIN
 SELECT RAISE(ABORT,'invalid course text') WHERE instr(NEW.department,char(0)) > 0 OR instr(NEW.code,char(0)) > 0 OR instr(NEW.name,char(0)) > 0 OR length(trim(NEW.name, char(9,10,11,12,13,32,133,160,5760,8192,8193,8194,8195,8196,8197,8198,8199,8200,8201,8202,8232,8233,8239,8287,12288))) = 0 OR (NEW.stag_id IS NOT NULL AND (instr(NEW.stag_id,char(0)) > 0 OR length(trim(NEW.stag_id, char(9,10,11,12,13,32,133,160,5760,8192,8193,8194,8195,8196,8197,8198,8199,8200,8201,8202,8232,8233,8239,8287,12288))) = 0));
END;
CREATE TRIGGER course_validation_0005_update BEFORE UPDATE ON courses BEGIN
 SELECT RAISE(ABORT,'invalid course text') WHERE instr(NEW.department,char(0)) > 0 OR instr(NEW.code,char(0)) > 0 OR instr(NEW.name,char(0)) > 0 OR length(trim(NEW.name, char(9,10,11,12,13,32,133,160,5760,8192,8193,8194,8195,8196,8197,8198,8199,8200,8201,8202,8232,8233,8239,8287,12288))) = 0 OR (NEW.stag_id IS NOT NULL AND (instr(NEW.stag_id,char(0)) > 0 OR length(trim(NEW.stag_id, char(9,10,11,12,13,32,133,160,5760,8192,8193,8194,8195,8196,8197,8198,8199,8200,8201,8202,8232,8233,8239,8287,12288))) = 0));
END;
CREATE TRIGGER edition_validation_0005_insert BEFORE INSERT ON course_editions BEGIN
 SELECT RAISE(ABORT,'invalid edition name') WHERE instr(NEW.name,char(0)) > 0 OR length(trim(NEW.name, char(9,10,11,12,13,32,133,160,5760,8192,8193,8194,8195,8196,8197,8198,8199,8200,8201,8202,8232,8233,8239,8287,12288))) = 0;
END;
CREATE TRIGGER edition_validation_0005_update BEFORE UPDATE ON course_editions BEGIN
 SELECT RAISE(ABORT,'invalid edition name') WHERE instr(NEW.name,char(0)) > 0 OR length(trim(NEW.name, char(9,10,11,12,13,32,133,160,5760,8192,8193,8194,8195,8196,8197,8198,8199,8200,8201,8202,8232,8233,8239,8287,12288))) = 0;
END;
