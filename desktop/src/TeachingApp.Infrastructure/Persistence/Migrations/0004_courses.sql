ALTER TABLE courses ADD COLUMN archived INTEGER NOT NULL DEFAULT 0 CHECK(archived IN (0,1));
ALTER TABLE course_editions ADD COLUMN completion_type TEXT NOT NULL DEFAULT 'none' CHECK(completion_type IN ('none','credit','exam','credit_exam'));
-- Abort the migration atomically if legacy data cannot satisfy the new constraints.
CREATE TABLE course_validation_preflight (valid INTEGER NOT NULL CHECK(valid=1));
INSERT INTO course_validation_preflight SELECT 0 FROM courses WHERE length(trim(department, char(9)||char(10)||char(13)||' '))=0 OR length(trim(code, char(9)||char(10)||char(13)||' '))=0 OR length(trim(name, char(9)||char(10)||char(13)||' '))=0 OR trim(department) GLOB '*[^A-Za-z0-9_-]*' OR trim(code) GLOB '*[^A-Za-z0-9_-]*';
INSERT INTO course_validation_preflight SELECT 0 FROM course_editions WHERE length(trim(name, char(9)||char(10)||char(13)||' '))=0;
DROP TABLE course_validation_preflight;
UPDATE courses SET department=upper(trim(department)), code=upper(trim(code)), stag_id=NULLIF(trim(stag_id), '');
CREATE UNIQUE INDEX ux_courses_normalized_code ON courses(upper(trim(department)), upper(trim(code)));
CREATE UNIQUE INDEX ux_courses_normalized_stag ON courses(trim(stag_id)) WHERE stag_id IS NOT NULL;
CREATE TRIGGER validate_course_insert BEFORE INSERT ON courses BEGIN
 SELECT RAISE(ABORT,'invalid course') WHERE length(trim(NEW.department, char(9)||char(10)||char(13)||' '))=0 OR length(trim(NEW.code, char(9)||char(10)||char(13)||' '))=0 OR length(trim(NEW.name, char(9)||char(10)||char(13)||' '))=0 OR NEW.department GLOB '*[^A-Z0-9_-]*' OR NEW.code GLOB '*[^A-Z0-9_-]*' OR (NEW.stag_id IS NOT NULL AND length(trim(NEW.stag_id))=0);
END;
CREATE TRIGGER validate_course_update BEFORE UPDATE ON courses BEGIN
 SELECT RAISE(ABORT,'invalid course') WHERE length(trim(NEW.department, char(9)||char(10)||char(13)||' '))=0 OR length(trim(NEW.code, char(9)||char(10)||char(13)||' '))=0 OR length(trim(NEW.name, char(9)||char(10)||char(13)||' '))=0 OR NEW.department GLOB '*[^A-Z0-9_-]*' OR NEW.code GLOB '*[^A-Z0-9_-]*' OR (NEW.stag_id IS NOT NULL AND length(trim(NEW.stag_id))=0);
END;
CREATE TRIGGER validate_edition_insert BEFORE INSERT ON course_editions BEGIN
 SELECT RAISE(ABORT,'invalid edition name') WHERE length(trim(NEW.name, char(9)||char(10)||char(13)||' '))=0;
END;
CREATE TRIGGER validate_edition_update BEFORE UPDATE ON course_editions BEGIN
 SELECT RAISE(ABORT,'invalid edition name') WHERE length(trim(NEW.name, char(9)||char(10)||char(13)||' '))=0;
END;
