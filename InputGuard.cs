using System.Text.RegularExpressions;

// Keep guards scoped to the current line or token. An address earlier in a
// sentence must not disable correction in the next word.
static class InputGuard
{
    static readonly Regex Code = new(
        @"^(?:(?:const|let|var|def|class|function|using|import|namespace|public|private|async|struct|enum|#include)\s|(?:if|for|while|switch|catch)\s*\(|(?:git|npm|npx|pip|pip3|cargo|dotnet|kubectl|curl|ssh|sudo|winget|yarn|pnpm|gradle|cd|mkdir)\s+[-./\w]|docker\s+(?:run|ps|build|pull|push|image|compose|exec|start|stop|rm|logs|inspect|volume|network|container)\b|return\s+[^;]+;|(?:python3?|node|java|pwsh)\s+(?:-|\S+\.)|[\w.]+\s*(?:=>|:=|=)|(?:select|insert|delete|update)\s+(?:\*|into\b|from\b|\w+\s+from\b))",
        RegexOptions.CultureInvariant | RegexOptions.IgnoreCase | RegexOptions.NonBacktracking);
    static readonly Regex Address = new(
        @"(?:^[a-z][a-z0-9+.-]*://|^www\.|^[a-z]:[\\/]|^\.{1,2}/|[\w.-]+@[\w.-]*|[\w-]+\.(?:com|org|net|io|ru|рф|dev|app|ai|co|me|edu|gov|info|xyz|online|local|test|example|js|ts|cs|py|json|txt|exe|dll|md|zip|pdf)(?:\b|$))",
        RegexOptions.CultureInvariant | RegexOptions.IgnoreCase | RegexOptions.NonBacktracking);

    internal static bool CodeLine(string text)
    {
        int start=Math.Max(text.LastIndexOf('\n'),text.LastIndexOf('\r'))+1;
        var line=text.AsSpan(start).TrimStart();
        if(line.IsEmpty) return false;
        if(line.TrimEnd().IndexOfAny(" \t(=:")<0) return false;
        if(line.IndexOf("=>")>=0 || line.IndexOf("::")>=0 || line.IndexOf(" = ")>=0) return true;
        return Code.IsMatch(line);
    }

    internal static bool InsideCode(ReadOnlySpan<char> prior)
    {
        bool open=false;
        for(int i=prior.Length-1;i>=0 && prior[i]!='\n' && prior[i]!='\r';i--)
            if(prior[i]=='`') open=!open;
        return open;
    }

    internal static bool Token(string word)
    {
        if(word.IndexOfAny(['_', '\\', '=', '|', '+'])>=0 || word.StartsWith("--")) return true;
        if(word.Length>1 && (word[0] is '@' or '#' or '/' || word.Contains('`') && word[^1]=='`' && word[0]=='`')) return true;
        if(word.Contains('/') && word.IndexOf('/')<word.Length-1) return true;
        if(word.IndexOfAny(['.', '@', ':'])<0) return false;
        return Address.IsMatch(word);
    }
}

