using System;
using System.IO;

namespace Claudia
{
    /// <summary>立绘请求 https://claudia.data/characters/&lt;角色&gt;/&lt;图&gt; → 角色目录里的文件；
    /// 动画精灵图 https://claudia.data/characters/&lt;角色&gt;/anim/&lt;图&gt; → 角色目录\anim 里的文件；
    /// 动作音效 https://claudia.data/characters/&lt;角色&gt;/sfx/&lt;音&gt; → 角色目录\sfx 里的音频。
    /// 只认这三种形状、各自只认对应扩展名，别的（设置、character.json、目录跳转）一律不给。
    /// 不依赖 WebView2</summary>
    static class SpritePath
    {
        public const string AnimDir = "anim";
        public const string SfxDir = "sfx";
        public static bool IsSprite(string stem) => stem != "portrait" && stem != "portrait-card" && stem != "avatar";

        public static string AudioMime(string ext) =>
            ext == ".wav" ? "audio/wav" : ext == ".ogg" ? "audio/ogg" : ext == ".mp3" ? "audio/mpeg" : ext == ".m4a" ? "audio/mp4" : null;

        public static bool TryResolve(string charactersRoot, string absolutePath, out string file, out string mime)
        {
            file = mime = null;
            var parts = (absolutePath ?? "").Split('/');
            var sub = parts.Length == 5 ? parts[3] : null;
            var anim = sub == AnimDir;
            var sfx = sub == SfxDir;
            if ((parts.Length != 4 && !anim && !sfx) || parts[0] != "" || parts[1] != "characters") return false;
            var character = Uri.UnescapeDataString(parts[2]);
            var name = Uri.UnescapeDataString(parts[parts.Length - 1]);
            if (!SafeSegment(character) || !SafeSegment(name)) return false;
            var ext = Path.GetExtension(name).ToLowerInvariant();
            string resolvedMime = null;
            if (sfx) resolvedMime = AudioMime(ext);
            else if (ext == ".webp" || ext == ".png") resolvedMime = ext == ".webp" ? "image/webp" : "image/png";
            if (resolvedMime == null) return false;
            var root = Path.GetFullPath(charactersRoot).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
            var full = sub != null
                ? Path.GetFullPath(Path.Combine(root, character, sub, name))
                : Path.GetFullPath(Path.Combine(root, character, name));
            if (!full.StartsWith(root, StringComparison.OrdinalIgnoreCase)) return false;
            file = full;
            mime = resolvedMime;
            return true;
        }

        // 一段目录名 / 文件名：解码后不能是空、. 、..，不能带路径分隔符、盘符冒号、Windows 不认的字符，结尾不能是点或空格
        // （Windows 会悄悄去掉结尾的点和空格，换成另一个文件）。按 Windows 文件名规则校验
        const string Bad = "/\\:*?\"<>|";
        static bool SafeSegment(string s)
        {
            if (string.IsNullOrWhiteSpace(s) || s == "." || s == ".." || s.EndsWith(".") || s.EndsWith(" ")) return false;
            foreach (var c in s) if (c < 32 || Bad.IndexOf(c) >= 0) return false;
            return s.IndexOfAny(Path.GetInvalidFileNameChars()) < 0;
        }
    }
}
