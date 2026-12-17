@echo off
rem Runs adpt over the documentation files of the libraries covered by the catalog, the .NET runtime and the package libraries listed below, and updates their code contracts in ContractCatalog\Contracts.
rem Each documentation file is converted into Contracts\<assembly name>\<assembly version>\contracts.json. adpt updates an existing contract rather than replacing it, and writes the same file when the documentation is the same, so running this file again changes nothing until a library is updated.
rem Only documentation files with the assembly of the same name next to them are converted, since the version of that assembly gives the name of the version directory.
rem adpt is the command of the C-Sharp-V.AdptCommand dotnet tool, installed globally. Set ADPT to the path of another executable to use it instead.
rem Usage: update-contracts.bat [release]
rem release selects the release of .NET whose reference pack is converted, as a major version (10) or a major and minor version (10.0). By default, it is the latest release installed.
setlocal EnableExtensions

set "RELEASE=%~1"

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

rem The runtime is the reference pack of the latest release of .NET installed, or of the release given as argument. Contracts of other releases are kept, but not updated.
call :FindRuntimeDocDir
if "%RUNTIMEDOCDIR%"=="" (
    if "%RELEASE%"=="" (
        echo No Microsoft.NETCore.App.Ref pack found under "%ProgramFiles%\dotnet\packs".
    ) else (
        echo No Microsoft.NETCore.App.Ref pack of .NET %RELEASE% found under "%ProgramFiles%\dotnet\packs".
    )
    exit /b 1
)
call :ProcessDirectory "%RUNTIMEDOCDIR%"

rem Libraries of packages that clients reference with an older version than the runtime, for example on netstandard2.0. Each line gives the package id, its version and the target framework of its library.
if "%NUGET_PACKAGES%"=="" (set "PACKAGEROOT=%USERPROFILE%\.nuget\packages") else (set "PACKAGEROOT=%NUGET_PACKAGES%")
call :ProcessPackage system.collections.immutable 8.0.0 netstandard2.0
call :ProcessPackage system.text.json 8.0.6 netstandard2.0

rem Libraries of C#V packages. The net10.0 library is used, since the netstandard2.0 one also documents polyfills, and both have the same assembly version.
call :ProcessPackage c-sharp-v.datamodel 7.0.0 net10.0
call :ProcessPackage c-sharp-v.datamodelextensions 5.0.0 net10.0

del "%BACKUP%" 2>nul
echo.
echo %ADDED% added, %UPDATED% updated, %UNCHANGED% unchanged, %FAILED% failed.
if %FAILED% gtr 0 exit /b 1
exit /b 0

:FindRuntimeDocDir
rem Directories are sorted as versions, so that 10.0 comes after 9.0. Preview releases are not valid versions, and are skipped. When RELEASE is set, only the packs of that release are considered.
set "PACKDIR=%ProgramFiles%\dotnet\packs\Microsoft.NETCore.App.Ref"
set "RUNTIMEDOCDIR="
for /f "delims=" %%D in ('powershell -NoProfile -Command "$Pack = Get-ChildItem -Directory -LiteralPath $env:PACKDIR -ErrorAction SilentlyContinue | Where-Object { $Version = $_.Name -as [version]; $Version -and (-not $env:RELEASE -or $env:RELEASE -eq ('' + $Version.Major) -or $env:RELEASE -eq ('' + $Version.Major + '.' + $Version.Minor)) } | Sort-Object { [version]$_.Name } | Select-Object -Last 1; if ($Pack) { $Version = [version]$Pack.Name; Join-Path $Pack.FullName ('ref\net' + $Version.Major + '.' + $Version.Minor) }"') do set "RUNTIMEDOCDIR=%%D"
exit /b 0

:ProcessPackage
set "PACKAGEDOCDIR=%PACKAGEROOT%\%~1\%~2\lib\%~3"
if not exist "%PACKAGEDOCDIR%" (
    set /a FAILED+=1
    echo Package %~1 %~2 not found in "%PACKAGEROOT%". Restore it, for example by building a project that references it.
    exit /b 0
)
call :ProcessDirectory "%PACKAGEDOCDIR%"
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
