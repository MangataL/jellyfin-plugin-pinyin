using System.Text;
using System.Text.RegularExpressions;
using ToolGood.Words.Pinyin;

namespace Jellyfin.Plugin.Pinyin;

public enum Operation { Fill, Rebuild, Restore, Automatic }

public sealed class Transliterator
{
    private readonly bool _initials;
    private readonly bool _skipLatin;
    private readonly (string Word, string Value)[] _rules;

    public Transliterator(bool initials, bool skipLatin, string? overrides)
    {
        _initials = initials;
        _skipLatin = skipLatin;
        var rules = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var line in (overrides ?? "").Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
        {
            var pair = line.Split('=', 2, StringSplitOptions.TrimEntries);
            if (pair.Length != 2 || !Regex.IsMatch(pair[0], @"^[\u3400-\u9fff]+$"))
                throw new ArgumentException("词典格式应为 重庆=chong qing");
            var syllables = pair[1].ToLowerInvariant().Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (syllables.Length != pair[0].Length || syllables.Any(s => !Regex.IsMatch(s, "^[a-zv]+$")))
                throw new ArgumentException("每个汉字需要一个不带声调的音节，用空格分隔");
            rules[pair[0]] = initials ? new string(syllables.Select(s => s[0]).ToArray()) : string.Concat(syllables);
        }

        _rules = rules.OrderByDescending(p => p.Key.Length).Select(p => (p.Key, p.Value)).ToArray();
    }

    public string? Convert(string name)
    {
        if (string.IsNullOrWhiteSpace(name) || (_skipLatin && !Regex.IsMatch(name, @"[\u3400-\u9fff]")))
            return null;

        var result = new StringBuilder();
        var start = 0;
        for (var i = 0; i < name.Length; i++)
        {
            foreach (var (word, value) in _rules)
            {
                if (!name.AsSpan(i).StartsWith(word, StringComparison.Ordinal)) continue;
                result.Append(Default(name[start..i])).Append(value);
                start = i + word.Length;
                i = start - 1;
                break;
            }
        }
        result.Append(Default(name[start..]));
        return string.Concat(result.ToString().Trim().ToLowerInvariant().EnumerateRunes().Take(50));
    }

    private string Default(string s) => s.Length == 0 ? "" :
        _initials ? WordsHelper.GetFirstPinyin(s) : WordsHelper.GetPinyin(s);
}

// A pending write can be recovered after a crash on either side of Jellyfin's save.
public sealed record Change(string? Original, string Written, string? Previous = null, bool Pending = false)
{
    public bool Owns(string? current) => current == Written || (Pending && Previous == current);
}

public static class Policy
{
    public static bool MayWrite(Operation op, string? current, Change? history, bool preserve)
    {
        if (op == Operation.Restore) return history != null && history.Owns(current);
        if (history != null && !history.Owns(current) && preserve) return false;
        if (string.IsNullOrEmpty(current)) return true;
        if (op == Operation.Fill) return false;
        return history?.Owns(current) == true || !preserve;
    }
}
