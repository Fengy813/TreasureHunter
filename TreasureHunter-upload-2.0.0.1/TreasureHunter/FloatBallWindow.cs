using System;
using System.IO;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Textures;
using Dalamud.Interface.Windowing;
using Dalamud.Plugin.Services;

namespace TreasureHunter;

/// <summary>
/// 悬浮球 - 自定义贴图圆形悬浮球
/// 按住拖动移动；单击展开主面板；悬停滚轮调整大小（设置页也可调）
/// </summary>
public class FloatBallWindow : Window, IDisposable
{
    private readonly TreasureData _data;
    private readonly Configuration _config;
    private readonly Action _onClickExpand;
    private readonly ISharedImmediateTexture _ballTexture;
    private readonly ITextureProvider _tex;

    private string _avatarCached = "\0";
    private ISharedImmediateTexture? _avatarTex;

    private float _bobTimer;
    private bool _hovered;
    private bool _moved;
    private bool _dbl;
    private bool _right;
    private int _edge; // 0无 1左 2右 3上 4下
    private string? _ballDice;
    private DateTime _ballDiceTime = DateTime.MinValue;
    private readonly Func<int, string> _onDice;
    private readonly Action? _onConfigChanged;
    private Vector2 _anchorPos;
    private bool _posApplied;

    public FloatBallWindow(TreasureData data, Configuration config, Action onClickExpand, ISharedImmediateTexture ballTexture, ITextureProvider tex, Func<int, string> onDice, Action? onConfigChanged = null)
        : base("挖宝悬浮球 ##TreasureHunterBall",
               ImGuiWindowFlags.NoDecoration |
               ImGuiWindowFlags.NoScrollbar |
               ImGuiWindowFlags.NoScrollWithMouse |
               ImGuiWindowFlags.NoBackground |
               ImGuiWindowFlags.NoSavedSettings |
               ImGuiWindowFlags.AlwaysAutoResize)
    {
        _data = data;
        _config = config;
        _onClickExpand = onClickExpand;
        _ballTexture = ballTexture;
        _tex = tex;
        _onDice = onDice;
        _onConfigChanged = onConfigChanged;
        _anchorPos = new Vector2(_config.FloatBallX, _config.FloatBallY);

        // 不使用 ImGui 自带的位置条件（NoSavedSettings 下不稳定），改为首帧显式 SetWindowPos 应用记忆坐标
        Position = null;
        PositionCondition = ImGuiCond.None;

        RespectCloseHotkey = false;
        ShowCloseButton = false;
        IsOpen = true;
    }

    public override void PreDraw()
    {
        _bobTimer += ImGui.GetIO().DeltaTime;

        // 尺寸跟随配置（滚轮/设置页可调）
        int s = Math.Clamp(_config.FloatBallSize, 48, 160);
        SizeConstraints = new WindowSizeConstraints
        {
            MinimumSize = new Vector2(s, s),
            MaximumSize = new Vector2(s, s)
        };

        // 启动首帧：把上次离开时的坐标限制在屏幕内并应用
        if (!_posApplied)
        {
            var ds0 = ImGui.GetIO().DisplaySize;
            _anchorPos.X = Math.Clamp(_anchorPos.X, 0f, Math.Max(0f, ds0.X - s));
            _anchorPos.Y = Math.Clamp(_anchorPos.Y, 0f, Math.Max(0f, ds0.Y - s));
            _config.FloatBallX = _anchorPos.X;
            _config.FloatBallY = _anchorPos.Y;
            ImGui.SetWindowPos(_anchorPos);
            _posApplied = true;
        }

        // 360加速球式贴边隐藏：吸附后大半隐入边缘，悬停滑出（仅动画窗口坐标，不改记忆停靠坐标）
        if (_edge != 0 && !ImGui.IsMouseDragging(ImGuiMouseButton.Left))
        {
            var ds = ImGui.GetIO().DisplaySize;
            var p = ImGui.GetWindowPos();
            var target = p;
            float hide = s * 0.55f, show = 4f;
            switch (_edge)
            {
                case 1: target.X = _hovered ? show : -hide; break;
                case 2: target.X = _hovered ? ds.X - s - show : ds.X - s + hide; break;
                case 3: target.Y = _hovered ? show : -hide; break;
                case 4: target.Y = _hovered ? ds.Y - s - show : ds.Y - s + hide; break;
            }
            var k = Math.Min(1f, ImGui.GetIO().DeltaTime * 12f);
            ImGui.SetWindowPos(p + (target - p) * k);
        }

        base.PreDraw();
    }

    public override void Draw()
    {
        var pal = ThemePalette.Get(_config.Theme);
        float res = Math.Clamp(ImGui.GetIO().DisplaySize.Y / 1080f, 0.8f, 2.5f);
        ImGui.SetWindowFontScale(_config.FontScale * (_config.AutoFontScale ? res : 1f) * pal.FontMul);
        float S = Math.Clamp(_config.FloatBallSize, 48, 160);
        float k = S / 84f; // 相对基准尺寸的缩放

        var pos = ImGui.GetWindowPos();
        var dl = ImGui.GetWindowDrawList();

        // 轻微上下浮动
        float bob = (float)Math.Sin(_bobTimer * 2.5f) * 2f * k;
        var center = pos + new Vector2(S / 2, S / 2 - 2 * k + bob);
        float radius = 37f * k;

        // 阴影
        dl.AddCircleFilled(center + new Vector2(1.5f * k, 2.5f * k), radius, 0x66000000);

        // 外圈光环（悬停时变樱花粉加粗）
        uint ringCol = ImGui.ColorConvertFloat4ToU32(_hovered
            ? pal.Warn
            : new Vector4(pal.Accent.X, pal.Accent.Y, pal.Accent.Z, 0.8f));
        dl.AddCircle(center, radius, ringCol, 0, (_hovered ? 3.5f : 2.5f) * k);

        // 贴图本体（圆形裁剪好的 PNG）
        float imgSize = 68f * k;
        var wrap = ResolveBall().GetWrapOrDefault();
        if (wrap != null && wrap.Width > 0)
        {
            // 方形上传自动圆形适配（中心裁剪防拉伸）
            AvatarUtil.DrawCircle(dl, wrap, center - new Vector2(imgSize / 2, imgSize / 2), imgSize);
        }
        else
        {
            dl.AddCircleFilled(center, 34f * k, 0xDD2A2040);
            var icon = "宝";
            var sz = ImGui.CalcTextSize(icon);
            dl.AddText(center - sz / 2, 0xFFFFFFFF, icon);
        }

        // 右下角徽章：地图数（盈利绿 / 亏损红）
        double profit = _data.CalculateProfit(_config);
        string badge = _data.MapNum.ToString();
        uint badgeTextCol = _data.MapNum == 0 ? 0xFFAAAAAAu : (profit >= 0 ? 0xFF8CE68Cu : 0xFF998CFFu);
        var ts = ImGui.CalcTextSize(badge);
        var bc = center + new Vector2(27 * k, 27 * k);
        var bmin = bc - new Vector2(ts.X / 2 + 6 * k, 10 * k);
        var bmax = bc + new Vector2(ts.X / 2 + 6 * k, 10 * k);
        dl.AddRectFilled(bmin, bmax, 0xEE382840, 9f * k);
        dl.AddRect(bmin, bmax, ImGui.ColorConvertFloat4ToU32(new Vector4(pal.Accent.X, pal.Accent.Y, pal.Accent.Z, 0.53f)), 9f * k);
        dl.AddText(bc - ts / 2, badgeTextCol, badge);

        // 交互热区：拖动移动 / 单击展开 / 滚轮调大小
        ImGui.SetCursorScreenPos(pos);
        ImGui.InvisibleButton("##ball_hit", new Vector2(S, S));
        _hovered = ImGui.IsItemHovered();

        // 双击回默认位置
        if (_hovered && ImGui.IsMouseDoubleClicked(ImGuiMouseButton.Left))
        {
            _dbl = true;
            _edge = 0;
            _anchorPos = new Vector2(400, 300);
            ImGui.SetWindowPos(_anchorPos);
            _config.FloatBallX = 400;
            _config.FloatBallY = 300;
            _onConfigChanged?.Invoke();
        }

        // 次级彩蛋：右键掷二选一骰子，Ctrl+右键三选一
        if (_hovered && ImGui.IsItemClicked(ImGuiMouseButton.Right))
        {
            _right = true;
            _ballDice = _onDice(ImGui.GetIO().KeyCtrl ? 3 : 2);
            _ballDiceTime = DateTime.Now;
        }

        if (_hovered)
        {
            float wheel = ImGui.GetIO().MouseWheel;
            if (wheel != 0)
                _config.FloatBallSize = Math.Clamp(_config.FloatBallSize + (int)(wheel * 8), 48, 160);
        }

        if (ImGui.IsItemActive() && ImGui.IsMouseDragging(ImGuiMouseButton.Left))
        {
            _moved = true;
            _edge = 0;
            var np = ImGui.GetWindowPos() + ImGui.GetIO().MouseDelta;
            ImGui.SetWindowPos(np);
            _anchorPos = np; // 记录拖动停靠坐标（不含贴边隐藏动画偏移）
        }

        if (ImGui.IsItemDeactivated())
        {
            if (_moved) { SnapToEdge(); SavePosition(); }
            else if (!_dbl && !_right)
                _onClickExpand();
            _moved = false;
            _dbl = false;
            _right = false;
        }

        if (_hovered)
        {
            ImGui.BeginTooltip();
            ImGui.Text($"盈亏: {(profit >= 0 ? "+" : "")}{profit:N0} G");
            if (_ballDice != null && (DateTime.Now - _ballDiceTime).TotalSeconds < 4)
                ImGui.Text($"骰子: {_ballDice}");
            ImGui.TextColored(new Vector4(0.7f, 0.7f, 0.7f, 1f), "单击展开 / 拖动 / 滚轮大小 / 双击复位 / 右键掷骰(Ctrl三选一)");
            ImGui.EndTooltip();
        }
    }

    /// <summary>靠边自动吸附（基于停靠坐标）</summary>
    private void SnapToEdge()
    {
        var io = ImGui.GetIO();
        var p = _anchorPos;
        float s = Math.Clamp(_config.FloatBallSize, 48, 160);
        const float m = 8;
        var ds = io.DisplaySize;
        // 距边缘足够近→贴边隐藏型吸附；否则收回安全边距
        if (p.X < 48) _edge = 1;
        else if (p.X + s > ds.X - 48) _edge = 2;
        else if (p.Y < 48) _edge = 3;
        else if (p.Y + s > ds.Y - 48) _edge = 4;
        else
        {
            _edge = 0;
            p.X = Math.Clamp(p.X, m, Math.Max(m, ds.X - s - m));
            p.Y = Math.Clamp(p.Y, m, Math.Max(m, ds.Y - s - m));
            ImGui.SetWindowPos(p);
        }
        // 记忆坐标始终限制在屏幕内，下次启动直接显示在上次位置
        _anchorPos = new Vector2(Math.Clamp(p.X, 0f, Math.Max(0f, ds.X - s)), Math.Clamp(p.Y, 0f, Math.Max(0f, ds.Y - s)));
    }

    /// <summary>保存停靠坐标到配置并立即落盘（最后记录位置，按账号区分）</summary>
    private void SavePosition()
    {
        _config.FloatBallX = _anchorPos.X;
        _config.FloatBallY = _anchorPos.Y;
        _onConfigChanged?.Invoke();
    }

    private ISharedImmediateTexture ResolveBall() =>
        AvatarUtil.Resolve(_config.AvatarPath, _avatarCached, ref _avatarCached, ref _avatarTex, _ballTexture, _tex);

    public void Dispose() { }
}
