@echo off
chcp 65001 >nul
setlocal
REM ============================================
REM 挖宝会计 一键安装（双击即可）
REM 自动识别国服/国际服启动器，复制到 devPlugins
REM ============================================
echo === 挖宝会计 一键安装 ===
echo.

set "SRC=%~dp0"
set "BASE=%APPDATA%\XIVLauncherCN"
if not exist "%BASE%" set "BASE=%APPDATA%\XIVLauncher"
if not exist "%BASE%" (
    echo [错误] 找不到启动器目录，请先安装并运行过一次 XIVLauncher/蓝月。
    pause
    exit /b 1
)

set "DST=%BASE%\devPlugins\TreasureHunter"
mkdir "%DST%" 2>nul

copy /Y "%SRC%TreasureHunter.dll" "%DST%\" >nul
copy /Y "%SRC%TreasureHunter.json" "%DST%\" >nul
if exist "%SRC%Assets" xcopy /Y /E /I "%SRC%Assets" "%DST%\Assets" >nul

echo.
echo 安装完成: %DST%
echo 下一步: 重启游戏，输入 /treasure 打开面板
echo.
pause