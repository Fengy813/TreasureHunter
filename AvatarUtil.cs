using System;
using System.IO;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Textures;
using Dalamud.Interface.Textures.TextureWraps;

namespace TreasureHunter;

/// <summary>
/// 头像绘制与解析工具
/// </summary>
public static class AvatarUtil
{
    /// <summary>解析自定义头像路径，带缓存；无效时返回 fallback</summary>
    public static ISharedImmediateTexture Resolve(string path, string cachedPath, ref string cacheField, ref ISharedImmediateTexture? texField, ISharedImmediateTexture fallback, ITextureProvider tex)
    {
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
        {
            cacheField = "";
            texField = null;
            return fallback;
        }
        if (cacheField != path)
        {
            cacheField = path;
            texField = tex.GetFromFile(path);
        }
        return texField ?? fallback;
    }

    /// <summary>计算中心方形裁剪的 UV 范围</summary>
    public static void CenterSquareUv(IDalamudTextureWrap wrap, out Vector2 uv0, out Vector2 uv1)
    {
        float w = Math.Max(1, wrap.Width);
        float h = Math.Max(1, wrap.Height);
        float side = Math.Min(w, h);
        float u0 = (w - side) / 2 / w;
        float v0 = (h - side) / 2 / h;
        uv0 = new Vector2(u0, v0);
        uv1 = new Vector2(u0 + side / w, v0 + side / h);
    }

    /// <summary>圆形头像（方形上传自动适配为圆）</summary>
    public static void DrawCircle(ImDrawListPtr dl, IDalamudTextureWrap wrap, Vector2 p0, float size)
    {
        CenterSquareUv(wrap, out var uv0, out var uv1);
        dl.AddImageRounded(wrap.Handle, p0, p0 + new Vector2(size, size), uv0, uv1, 0xFFFFFFFF, size / 2);
    }

    /// <summary>圆角方形头像（横幅用，防拉伸）</summary>
    public static void DrawRounded(ImDrawListPtr dl, IDalamudTextureWrap wrap, Vector2 p0, float size, float rounding)
    {
        CenterSquareUv(wrap, out var uv0, out var uv1);
        dl.AddImageRounded(wrap.Handle, p0, p0 + new Vector2(size, size), uv0, uv1, 0xFFFFFFFF, rounding);
    }
}