@echo off
setlocal

set "SCRIPT_DIR=%~dp0"
for %%I in ("%SCRIPT_DIR%..\..") do set "CLIENT_ROOT=%%~fI"
set "LUBAN_DLL=%SCRIPT_DIR%Tools\Luban\Luban.dll"
set "CONF_ROOT=%SCRIPT_DIR%"

if not exist "%LUBAN_DLL%" (
  echo Luban.dll not found: %LUBAN_DLL%
  echo Put Luban tool files under Client\Tools\Luban\Tools\Luban\.
  exit /b 1
)

python "%CONF_ROOT%generate_tables.py"
if errorlevel 1 exit /b %errorlevel%

dotnet "%LUBAN_DLL%" ^
  -t client ^
  -c cs-simple-json ^
  -d json ^
  --conf "%CONF_ROOT%luban.conf" ^
  -x outputCodeDir="%CLIENT_ROOT%\Packages\com.topdown.data\Runtime\Generated" ^
  -x outputDataDir="%CLIENT_ROOT%\Assets\Data\Table" ^
  -x pathValidator.rootDir="%CLIENT_ROOT%" ^
  %*

endlocal
