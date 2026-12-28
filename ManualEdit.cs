using System.Windows.Automation;
using System.Windows.Automation.Text;

static class ManualEdit
{
    internal static string? Last(string text)
    {
        int end=text.TrimEnd(' ').Length;
        if(end==0) return null;
        int i=end;
        while(i>0 && !char.IsWhiteSpace(text[i-1])) i--;
        var tail=text[i..];
        return tail.Length<=Burst.Limit && tail.Any(char.IsLetter) &&
            tail.All(c=>!char.IsControl(c) && !char.IsSurrogate(c) &&
                char.GetUnicodeCategory(c)!=System.Globalization.UnicodeCategory.NonSpacingMark) ? tail : null;
    }
    internal static string? Read(AutomationElement field,ActionKey action)
    {
        if(field.GetCurrentPropertyValue(AutomationElement.IsPasswordProperty,true) is not false ||
           !field.Current.HasKeyboardFocus || !field.Current.IsEnabled ||
           (field.Current.ControlType!=ControlType.Edit && field.Current.ControlType!=ControlType.Document &&
            field.Current.ControlType!=ControlType.ComboBox) ||
           !field.TryGetCurrentPattern(TextPattern.Pattern,out var pattern)) return null;
        var selection=((TextPattern)pattern).GetSelection();
        if(selection.Length!=1) return null;
        var r=selection[0];
        const TextPatternRangeEndpoint start=TextPatternRangeEndpoint.Start,end=TextPatternRangeEndpoint.End;
        if(r.GetAttributeValue(TextPattern.IsReadOnlyAttribute) is true) return null;
        if(action==ActionKey.Selection)
        {
            var text=r.GetText(257);
            return text.Length is >0 and <=256 && text.All(c=>!char.IsControl(c) && !char.IsSurrogate(c)) ? text : null;
        }
        if(r.CompareEndpoints(start,r,end)!=0) return null;
        var after=r.Clone();
        after.MoveEndpointByUnit(end,TextUnit.Character,1);
        var next=after.GetText(2);
        if(next.Length!=0 && !char.IsWhiteSpace(next[0])) return null;
        r.MoveEndpointByUnit(start,TextUnit.Character,-(Burst.Limit+1));
        return Last(r.GetText(100));
    }

    internal static string Flip(string input)
    {
        var words=input.Split(' ');
        for(int i=0;i<words.Length;i++)
        {
            var word=words[i];
            int n=word.TrimEnd('.',',','!', '?',':',';',')','»').Length;
            if(n==0) continue;
            if(Layout.Has(Layout.Flip(word))) n=word.Length;
            words[i]=string.Join('"',word[..n].Split('"').Select(Layout.Flip))+word[n..];
        }
        return string.Join(' ',words);
    }

    internal static (string Text,int Language) Convert(string input)
    {
        var result=Flip(input);
        bool ru=result.Any(c=>c is >= 'А' and <= 'я' or 'Ё' or 'ё');
        bool en=result.Any(c=>c is >= 'a' and <= 'z' or >= 'A' and <= 'Z');
        return (result,ru==en ? 0 : ru ? 1049 : 1033);
    }

    internal static (string Text,int Language) Careful(string input)
    {
        if(!input.EndsWith(' ') || InputGuard.CodeLine(input)) return (input,0);
        string? last=Last(input);
        if(last==null) return (input,0);
        var word=last.TrimEnd();
        if(word.Length<4 || !word.All(char.IsLetter) || word.All(char.IsUpper) ||
            Layout.Has(word) || Personal.Protected(word)) return (input,0);
        var other=Layout.Flip(word);
        if(!other.All(char.IsLetter) || Layout.Frequency(other)<1000) return (input,0);
        return (input[..^last.Length]+other+last[word.Length..],other[0]>='Ё'?1049:1033);
    }
}
