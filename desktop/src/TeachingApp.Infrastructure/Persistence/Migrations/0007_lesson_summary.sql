ALTER TABLE lessons ADD COLUMN summary TEXT NOT NULL DEFAULT '';
CREATE TRIGGER lesson_summary_guard_insert BEFORE INSERT ON lessons WHEN instr(NEW.summary,char(0))>0 BEGIN SELECT RAISE(ABORT,'invalid lesson summary'); END;
CREATE TRIGGER lesson_summary_guard_update BEFORE UPDATE ON lessons WHEN instr(NEW.summary,char(0))>0 BEGIN SELECT RAISE(ABORT,'invalid lesson summary'); END;
