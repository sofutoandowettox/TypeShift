using System.IO;
using System.Reflection;

static class Layout
{
    const string En = "qwertyuiop[]asdfghjkl;'zxcvbnm,.`QWERTYUIOP{}ASDFGHJKL:\"ZXCVBNM<>~";
    const string Ru = "йцукенгшщзхъфывапролджэячсмитьбюёЙЦУКЕНГШЩЗХЪФЫВАПРОЛДЖЭЯЧСМИТЬБЮЁ";
    static readonly Dictionary<string,int> counts=new(StringComparer.OrdinalIgnoreCase);
    static readonly HashSet<string> Words = Load();

    static HashSet<string> Load()
    {
        var words = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var lang in new[] {"en", "ru"})
        {
            using var reader = new StreamReader(Assembly.GetExecutingAssembly()
                .GetManifestResourceStream($"LanguageFix.{lang}.txt")!);
            while (reader.ReadLine() is string line)
            {
                var parts=line.Split(' ');
                words.Add(parts[0]);
                if(int.TryParse(parts[^1],out int count)) counts[parts[0]]=Math.Max(count,counts.GetValueOrDefault(parts[0]));
            }
        }
        words.UnionWith("раскладка раскладку клавиатура клавиатуре программирование питон гитхаб github openai chatgpt javascript telegram".Split());
        return words;
    }

    public static IEnumerable<string> Dictionary => Words;
    internal static int Frequency(string word) => counts.GetValueOrDefault(word);
    public static bool Has(string s) => Words.Contains(s);
    internal static int KeyIndex(char ch)
    {
        char c=char.ToLowerInvariant(ch);
        return 1+Math.Max(En.IndexOf(c),Ru.IndexOf(c));
    }
    public static bool IsKey(char c) => En.Contains(c) || Ru.Contains(c);
    public static string Flip(string s) => new(s.Select(c =>
    {
        int i = En.IndexOf(c);
        if (i >= 0) return Ru[i];
        i = Ru.IndexOf(c);
        return i >= 0 ? En[i] : c;
    }).ToArray());

    public static string Fix(string token)
    {
        if (token.Length is < 2 or > 48 || token.Any(char.IsDigit) ||
            token.IndexOfAny(['@','/','\\','_','#','=']) >= 0) return token;
        // A comma can mean б, a period can mean ю. Try the entire token first.
        var core = token.TrimEnd('.', ',', '!', '?', ':', ';', ')', '…', '»', '"');
        if (Words.Contains(core) || Words.Contains(token)) return token;
        foreach (string part in new[] {token, core})
        {
            if (part.Length < 2 || part.Count(char.IsLetter) < 2 ||
                part.Skip(1).Any(char.IsUpper) && part.Any(char.IsLower)) continue;
            var other = Flip(part);
            if (other.All(char.IsLetter) && Words.Contains(other) &&
                (part.All(En.Contains) || part.All(Ru.Contains)))
                return other + token[part.Length..];
        }
        return token;
    }
}


