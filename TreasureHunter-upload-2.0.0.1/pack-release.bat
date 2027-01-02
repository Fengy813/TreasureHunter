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
powershell -NoProfile -Command "Compress-Archive -Path '%DIST%\*' -DestinationPath '%ROOT%TreasureHunter.zip' -Force"

echo.
echo dist/ 、icon.png 、根目录 TreasureHunter.zip 已刷新。
echo 过渡期: 提交以上文件后玩家即可安装/更新（raw 直链）。
echo 正式期: git tag v2.0.0.1 并推送 → CI 发布 Release，之后可把下载链切回 Releases。
pause