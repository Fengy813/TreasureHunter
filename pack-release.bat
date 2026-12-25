@echo off
chcp 65001 >nul
setlocal
REM ============================================
REM 维护者用：编译 + 刷新仓库分发文件
REM 产物: latest.zip / icon.png（根目录单文件）
REM 提交 latest.zip / icon.png / pluginmaster.json 到 GitHub 即完成更新
REM ============================================
cd /d "%~dp0TreasureHunter"
dotnet build -c Release
if %ERRORLEVEL% NEQ 0 (echo 编译失败 & pause & exit /b 1)

set "ROOT=%~dp0"
set "STAGE=%ROOT%release-stage"
if exist "%STAGE%" rmdir /s /q "%STAGE%"
mkdir "%STAGE%"
copy /Y "bin\Release\TreasureHunter.dll" "%STAGE%\" >nul
copy /Y "bin\Release\TreasureHunter.json" "%STAGE%\" >nul
xcopy /Y /E /I "bin\Release\Assets" "%STAGE%\Assets" >nul

if exist "%ROOT%latest.zip" del /q "%ROOT%latest.zip"
powershell -NoProfile -Command "Add-Type -AssemblyName System.IO.Compression.FileSystem; [System.IO.Compression.ZipFile]::CreateFromDirectory('%STAGE%', '%ROOT%latest.zip')"
copy /Y "%ROOT%TreasureHunter\Assets\icon.png" "%ROOT%icon.png" >nul
rmdir /s /q "%STAGE%"

echo.
echo 仓库包: %ROOT%latest.zip
echo 提交到 GitHub: latest.zip / icon.png / pluginmaster.json（根目录单文件）
pause