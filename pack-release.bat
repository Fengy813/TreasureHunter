@echo off
chcp 65001 >nul
setlocal
REM ============================================
REM 维护者用：编译 + 刷新 dist/（CI 发布源）
REM 流程：本脚本刷新 dist/ 与 icon.png → 提交 → 打 tag(vX.Y.Z) 推送
REM       GitHub Actions 自动打包 dist 为 TreasureHunter.zip 并发布 Release
REM       pluginmaster 指向 releases/latest/download/TreasureHunter.zip
REM ============================================
cd /d "%~dp0TreasureHunter"
dotnet build -c Release
if %ERRORLEVEL% NEQ 0 (echo 编译失败 & pause & exit /b 1)

set "ROOT=%~dp0"
set "DIST=%ROOT%dist"
if exist "%DIST%" rmdir /s /q "%DIST%"
mkdir "%DIST%"
copy /Y "bin\Release\TreasureHunter.dll" "%DIST%\" >nul
copy /Y "bin\Release\TreasureHunter.json" "%DIST%\" >nul
xcopy /Y /E /I "bin\Release\Assets" "%DIST%\Assets" >nul
copy /Y "%ROOT%TreasureHunter\Assets\icon.png" "%ROOT%icon.png" >nul

echo.
echo dist/ 与 icon.png 已刷新。
echo 下一步: 提交 dist/ 与 icon.png → git tag v1.1.0 → git push --tags
echo CI 将自动发布 Release（TreasureHunter.zip），玩家端检查更新即可。
pause