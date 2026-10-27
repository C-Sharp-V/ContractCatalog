@echo off
rem Runs adpt over the documentation files of the libraries covered by the catalog, and updates their code contracts in ContractCatalog\Contracts.
rem Each documentation file is converted into Contracts\<assembly name>\<assembly version>\contracts.json. adpt updates an existing contract rather than replacing it, and writes the same file when the documentation is the same, so running this file again changes nothing until a library is updated.
rem Only documentation files with the assembly of the same name next to them are converted, since the version of that assembly gives the name of the version directory.
rem adpt is the command of the C-Sharp-V.AdptCommand dotnet tool, installed globally. Set ADPT to the path of another executable to use it instead.
rem Usage: update-contracts.bat
setlocal EnableExtensions

if "%ADPT%"=="" set "ADPT=adpt"
"%ADPT%" --help >nul 2>&1
if errorlevel 1 (
    echo adpt not found. Install it with "dotnet tool install --global C-Sharp-V.AdptCommand", or set ADPT to its path.
    exit /b 1
)

set "CONTRACTDIR=%~dp0ContractCatalog\Contracts"
set "BACKUP=%TEMP%\update-contracts-%RANDOM%.json"
set /a ADDED=0
set /a UPDATED=0
set /a UNCHANGED=0
set /a FAILED=0

rem The runtime is the reference pack of the latest release of .NET installed. Contracts of previous releases are kept, but no longer updated.
call :FindRuntimeDocDir
if "%RUNTIMEDOCDIR%"=="" (
    echo No Microsoft.NETCore.App.Ref pack found under "%ProgramFiles%\dotnet\packs".
    exit /b 1
)
call :ProcessDirectory "%RUNTIMEDOCDIR%"

del "%BACKUP%" 2>nul
echo.
echo %ADDED% added, %UPDATED% updated, %UNCHANGED% unchanged, %FAILED% failed.
if %FAILED% gtr 0 exit /b 1
exit /b 0

:FindRuntimeDocDir
rem Directories are sorted as versions, so that 10.0 comes after 9.0. Preview releases are not valid versions, and are skipped.
set "PACKDIR=%ProgramFiles%\dotnet\packs\Microsoft.NETCore.App.Ref"
set "RUNTIMEDOCDIR="
for /f "delims=" %%D in ('powershell -NoProfile -Command "$Pack = Get-ChildItem -Directory -LiteralPath $env:PACKDIR -ErrorAction SilentlyContinue | Where-Object { $_.Name -as [version] } | Sort-Object { [version]$_.Name } | Select-Object -Last 1; if ($Pack) { $Version = [version]$Pack.Name; Join-Path $Pack.FullName ('ref\net' + $Version.Major + '.' + $Version.Minor) }"') do set "RUNTIMEDOCDIR=%%D"
exit /b 0

:ProcessDirectory
echo Converting "%~1"
set "DOCDIR=%~1"
for /f "tokens=1,2" %%A in ('powershell -NoProfile -Command "Get-ChildItem -LiteralPath $env:DOCDIR -Filter *.xml | ForEach-Object { $Assembly = [IO.Path]::ChangeExtension($_.FullName, '.dll'); if (Test-Path -LiteralPath $Assembly) { $_.BaseName + ' ' + [Reflection.AssemblyName]::GetAssemblyName($Assembly).Version } }"') do call :ProcessFile "%DOCDIR%\%%A.xml" "%%A" "%%B"
exit /b 0

:ProcessFile
set "TARGETDIR=%CONTRACTDIR%\%~2\%~3"
set "CONTRACT=%TARGETDIR%\contracts.json"
set "ISNEW="
if exist "%CONTRACT%" (
    copy /y "%CONTRACT%" "%BACKUP%" >nul
) else (
    set "ISNEW=1"
    mkdir "%TARGETDIR%" 2>nul
)

rem Without stats and patterns, the messages printed to stdout are warnings. Only errors are shown.
"%ADPT%" "%~1" "%CONTRACT%" --no-stats --max-pattern-to-display 0 >nul
set "CODE=%ERRORLEVEL%"
if not "%CODE%"=="0" goto FileFailed

if defined ISNEW (
    set /a ADDED+=1
    echo Added %~2 %~3
    exit /b 0
)

fc /b "%BACKUP%" "%CONTRACT%" >nul
if errorlevel 1 (
    set /a UPDATED+=1
    echo Updated %~2 %~3
) else (
    set /a UNCHANGED+=1
)
exit /b 0

:FileFailed
set /a FAILED+=1
echo %~2 %~3 failed with exit code %CODE%.

rem adpt leaves an existing contract unchanged when it fails, but a new contract may be left with its default content, which the packer would accept.
if defined ISNEW (
    del "%CONTRACT%" 2>nul
    rd "%TARGETDIR%" 2>nul
    rd "%CONTRACTDIR%\%~2" 2>nul
)
exit /b 0
