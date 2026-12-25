@echo off
REM ============================================
REM TreasureHunter - 挖宝会计 Dalamud 插件
REM 一键编译脚本 (build.bat)
REM ============================================

echo === TreasureHunter 挖宝会计 - 编译脚本 ===
echo.

REM 设置 Dalamud dev 目录（国服）
set "DALAMUD_HOME=%APPDATA%\XIVLauncherCN\addon\Hooks\dev"

REM 如果国服路径不存在，尝试国际服路径
if not exist "%DALAMUD_HOME%" (
    set "DALAMUD_HOME=%APPDATA%\XIVLauncher\addon\Hooks\dev"
)

if not exist "%DALAMUD_HOME%" (
    echo [错误] 找不到 Dalamud dev 目录！
    echo 请确保已安装 XIVLauncherCN 并至少启动过一次游戏。
    echo 期望路径: %APPDATA%\XIVLauncherCN\addon\Hooks\dev
    pause
    exit /b 1
)

echo Dalamud dev 路径: %DALAMUD_HOME%
echo.

REM 检查 .NET SDK
dotnet --version >nul 2>&1
if %ERRORLEVEL% NEQ 0 (
    echo [错误] 未找到 .NET SDK！请安装 .NET 10.0 SDK
    pause
    exit /b 1
)
echo .NET SDK 版本:
dotnet --version
echo.

REM 进入项目目录
cd /d "%~dp0TreasureHunter"

echo --- 开始还原 NuGet 包 ---
dotnet restore
if %ERRORLEVEL% NEQ 0 (
    echo [错误] NuGet 还原失败！
    pause
    exit /b 1
)

echo.
echo --- 开始编译 ---
dotnet build -c Debug
if %ERRORLEVEL% NEQ 0 (
    echo [错误] 编译失败！
    pause
    exit /b 1
)

echo.
echo === 编译成功！ ===
echo.

REM --- 自动部署到卫月 devPlugins 目录 ---
set "DEVDIR=%APPDATA%\XIVLauncherCN\devPlugins\TreasureHunter"
if not exist "%DEVDIR%" mkdir "%DEVDIR%"
copy /Y "bin\Debug\TreasureHunter.dll" "%DEVDIR%\" >nul
copy /Y "bin\Debug\TreasureHunter.json" "%DEVDIR%\" >nul
if exist "bin\Debug\Assets" xcopy /Y /E /I "bin\Debug\Assets" "%DEVDIR%\Assets" >nul
echo 已自动部署到: %DEVDIR%
echo.
echo 产物位置:
echo   DLL: %~dp0TreasureHunter\bin\Debug\TreasureHunter.dll
echo   JSON: %~dp0TreasureHunter\bin\Debug\TreasureHunter.json
echo.
echo 下一步: 重启游戏（或在卫月设置里重载插件），输入 /treasure 查看效果
echo.
pause