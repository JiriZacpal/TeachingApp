@echo off
if "%~1"=="" (
  echo Pretahnete soubor .ipynb na START.cmd nebo zadejte cestu jako parametr.
  pause
  exit /b 1
)
python "%~dp0presenter.py" serve "%~1" --allow-edit --evaluate
pause
