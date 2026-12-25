@echo off
chcp 65001 >nul
setlocal
REM ============================================
REM 维护者用：编译 + 打发布包 + 更新仓库 dist/latest.zip
REM 产物: TreasureHunter-release.zip（含一键安装.bat）
REM       dist\latest.zip（自定义仓库用）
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
copy /Y "%ROOT%一键安装.bat" "%STAGE%\" >nul

if not exist "%ROOT%dist" mkdir "%ROOT%dist"
powershell -NoProfile -Command "Compress-Archive -Path '%STAGE%\*' -DestinationPath '%ROOT%TreasureHunter-release.zip' -Force; Compress-Archive -Path '%STAGE%\TreasureHunter.dll','%STAGE%\TreasureHunter.json','%STAGE%\Assets' -DestinationPath '%ROOT%dist\latest.zip' -Force"

echo.
echo 发布包: %ROOT%TreasureHunter-release.zip
echo 仓库包: %ROOT%dist\latest.zip
echo 记得把 dist\latest.zip 和 pluginmaster.json 提交到 GitHub
pause