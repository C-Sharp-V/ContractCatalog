@echo off

setlocal

call "%~dp0..\..\Certification\set_tokens.bat"

set PROJECTNAME=ContractCatalog
set TOKEN=%CSHARPV_CONTRACTCATALOG_CODECOV_TOKEN%
set TESTPROJECTNAME=%PROJECTNAME%.Test
set PLATFORM=x64
set CONFIGURATION=Debug
set FRAMEWORK=net10.0
set RESULTDIRECTORY=%~dp0TestResults\Coverage

set REPORTGENERATOR_VERSION=5.4.1
set REPORTGENERATOR=ReportGenerator.%REPORTGENERATOR_VERSION%
set REPORTGENERATOR_EXE=".\packages\%REPORTGENERATOR%\tools\net8.0\ReportGenerator.exe"

nuget install ReportGenerator -Version %REPORTGENERATOR_VERSION% -OutputDirectory packages
dotnet tool install -g dotnet-stryker --version 4.16.0

if '%TOKEN%' == '' goto error_console1
if not exist %REPORTGENERATOR_EXE% goto error_console2

if exist ".\Test\%TESTPROJECTNAME%\publish" rd /S /Q ".\Test\%TESTPROJECTNAME%\publish"

dotnet build ./Test/%TESTPROJECTNAME% /p:Platform=%PLATFORM% -c %CONFIGURATION% -f %FRAMEWORK%

if exist .\Test\%TESTPROJECTNAME%\*.log del .\Test\%TESTPROJECTNAME%\*.log
if exist "%RESULTDIRECTORY%" rd /S /Q "%RESULTDIRECTORY%"

rem Each test project writes its own report: with a single output file, each report would replace the previous one.
for %%P in (ContractCatalog ReaderWriter Packer) do dotnet test --project ".\Test\%%P.Test\%%P.Test.csproj" /p:Platform=%PLATFORM% -c %CONFIGURATION% --output Detailed --coverage --coverage-output-format cobertura --coverage-output "%RESULTDIRECTORY%\Coverage-%%P.xml"

if not exist "%RESULTDIRECTORY%\Coverage-*.xml" goto end
%REPORTGENERATOR_EXE% "-reports:%RESULTDIRECTORY%\Coverage-*.xml" -targetdir:.\CoverageReports -reporttypes:Html;TextSummary "-assemblyfilters:+CSharpV.ContractCatalog;+CSharpV.ContractCatalog.ReaderWriter;+CSharpV.ContractCatalog.Packer;" "-filefilters:-*.g.cs"
if exist .\CoverageReports\Summary.txt findstr /C:"coverage: " .\CoverageReports\Summary.txt

rem Each run starts in the folder of the test project: next to the solution file, Stryker would mutate every project of the solution and run every test project.
for %%P in (ContractCatalog ReaderWriter Packer) do (
    pushd ".\Test\%%P.Test"
    dotnet stryker --project "%%P.csproj" --config-file "stryker-config.json" --configuration:%CONFIGURATION% --output "%~dp0Test\%%P.Test" --reporter "html" --reporter "progress" --reporter "json"
    if exist ".gitignore" del ".gitignore"
    popd
)

rem The score of each project is printed once all runs are over, since the output of the runs is too long to find them. Errors and ignored mutants are not part of the score.
powershell -NoProfile -Command "foreach ($Name in 'ContractCatalog','ReaderWriter','Packer') { $Path = '.\Test\' + $Name + '.Test\reports\mutation-report.json'; if (-not (Test-Path $Path)) { Write-Host ($Name + ': no mutation report'); continue }; $Count = @{}; foreach ($File in (Get-Content -Raw $Path | ConvertFrom-Json).files.PSObject.Properties) { foreach ($Mutant in $File.Value.mutants) { $Count[$Mutant.status] = 1 + $Count[$Mutant.status] } }; $Detected = [int]$Count['Killed'] + [int]$Count['Timeout']; $Total = $Detected + [int]$Count['Survived'] + [int]$Count['NoCoverage']; $Score = if ($Total -gt 0) { (100 * $Detected / $Total).ToString('F2') + '%%' } else { 'n/a' }; Write-Host ('{0}: {1} ({2} killed, {3} timeout, {4} survived, {5} no coverage)' -f $Name, $Score, [int]$Count['Killed'], [int]$Count['Timeout'], [int]$Count['Survived'], [int]$Count['NoCoverage']) }"

goto end

:error_console1
echo ERROR: CodeCov token not set.
goto end

:error_console2
echo ERROR: ReportGenerator not found.
goto end

:error_not_built
echo ERROR: %TESTPROJECTNAME%.dll not built.
goto end

:end
if exist *.log del *.log
if exist *Result*.xml del *Result*.xml
