ALTER TABLE academic_years ADD COLUMN archived INTEGER NOT NULL DEFAULT 0 CHECK(archived IN (0,1));
CREATE TABLE academic_semesters (
    academic_year_id TEXT NOT NULL REFERENCES academic_years(id),
    semester_type TEXT NOT NULL CHECK(semester_type IN ('ZS','LS')),
    teaching_start TEXT NOT NULL,
    teaching_end TEXT NOT NULL,
    exam_start TEXT NOT NULL,
    exam_end TEXT NOT NULL,
    PRIMARY KEY(academic_year_id, semester_type),
    CHECK(teaching_start <= teaching_end AND teaching_end < exam_start AND exam_start <= exam_end)
);
CREATE UNIQUE INDEX ux_academic_years_normalized_name ON academic_years(trim(name) COLLATE NOCASE);
CREATE TRIGGER validate_semester_insert BEFORE INSERT ON academic_semesters BEGIN
    SELECT RAISE(ABORT, 'Semestr je mimo rozsah roku nebo je rok archivovan')
    WHERE NOT EXISTS (SELECT 1 FROM academic_years y WHERE y.id=NEW.academic_year_id
        AND y.archived=0 AND y.starts_on<=NEW.teaching_start AND y.ends_on>=NEW.exam_end);
    SELECT RAISE(ABORT, 'Semestry se prekryvaji') WHERE EXISTS (
        SELECT 1 FROM academic_semesters s WHERE s.academic_year_id=NEW.academic_year_id
        AND s.semester_type<>NEW.semester_type AND NEW.teaching_start<=s.exam_end AND s.teaching_start<=NEW.exam_end);
END;
CREATE TRIGGER validate_semester_update BEFORE UPDATE ON academic_semesters BEGIN
    SELECT RAISE(ABORT, 'Semestr je mimo rozsah roku nebo je rok archivovan')
    WHERE NOT EXISTS (SELECT 1 FROM academic_years y WHERE y.id=NEW.academic_year_id
        AND y.archived=0 AND y.starts_on<=NEW.teaching_start AND y.ends_on>=NEW.exam_end);
    SELECT RAISE(ABORT, 'Semestry se prekryvaji') WHERE EXISTS (
        SELECT 1 FROM academic_semesters s WHERE s.academic_year_id=NEW.academic_year_id
        AND s.semester_type<>NEW.semester_type AND NEW.teaching_start<=s.exam_end AND s.teaching_start<=NEW.exam_end);
END;
CREATE TRIGGER validate_year_dates BEFORE UPDATE OF starts_on, ends_on ON academic_years BEGIN
    SELECT RAISE(ABORT, 'Rozsah roku by vyloucil ulozeny semestr') WHERE EXISTS (
        SELECT 1 FROM academic_semesters s WHERE s.academic_year_id=NEW.id
        AND (s.teaching_start<NEW.starts_on OR s.exam_end>NEW.ends_on));
END;
