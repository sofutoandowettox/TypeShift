using System.Diagnostics;
using System.Windows.Automation;
using System.Windows.Automation.Text;

static class FirefoxBar
{
    internal static bool IsAddress(AutomationElement field)
    {
        var type=field.Current.ControlType;
        if(type!=ControlType.ComboBox && type!=ControlType.Edit) return false;
        var id=field.Current.AutomationId;
        if(id!="urlbar-input" && id!="urlbar" && type!=ControlType.ComboBox &&
           !field.Current.ClassName.Contains("urlbar-input")) return false;
        using var process=Process.GetProcessById(field.Current.ProcessId);
        if(!process.ProcessName.Equals("firefox",StringComparison.OrdinalIgnoreCase)) return false;
        bool named=id is "urlbar-input" or "urlbar" || field.Current.ClassName.Contains("urlbar-input");
        var node=field;
        for(int i=0;i<12;i++)
        {
            node=TreeWalker.RawViewWalker.GetParent(node);
            if(node==null) break;
            var parent=node.Current;
            if(parent.ControlType==ControlType.Document) return false;
            if(parent.AutomationId is "urlbar" or "urlbar-container") named=true;
            if(parent.ControlType==ControlType.ToolBar || parent.AutomationId=="nav-bar")
                return named || type==ControlType.ComboBox;
            if(parent.ControlType==ControlType.Window) break;
        }
        return named;
    }

    // Only the typed prefix can be a search query. Never classify the suggestion.
    internal static string? Query(string value,int start,int end,Burst keys,out bool whole)
    {
        whole=false;
        if(value.Length is 0 or >256 || end!=value.Length || start<=0 || start>end) return null;
        var typed=value[..start];
        if(typed.IndexOfAny(['.',':','/','\\','@','#','=','%','&','?','\r','\n','\t'])>=0) return null;
        var matched=keys.Match(typed);
        if(matched==null || matched.Length==0) return null;
        if(start!=end)
        {
            // A selected suffix is safe to discard only for a newly typed query.
            if(matched!=typed || typed.Length<3 || typed.Contains(' ') || !typed.All(char.IsLetter)) return null;
            whole=true;
        }
        return typed;
    }

    internal static string? Read(AutomationElement field,Burst keys,out bool whole,out int fingerprint)
    {
        whole=false;
        fingerprint=0;
        if(field.TryGetCurrentPattern(TextPattern.Pattern,out var pattern))
        {
            var text=(TextPattern)pattern;
            var selections=text.GetSelection();
            if(selections.Length==0) return FromValue(field,keys,out whole,out fingerprint);
            if(selections.Length!=1) return null;
            var r=selections[0];
            if(r.GetAttributeValue(TextPattern.IsReadOnlyAttribute) is true) return null;
            var doc=text.DocumentRange;
            var value=doc.GetText(257);
            if(value.Length>256) return null;
            var prefix=doc.Clone();
            prefix.MoveEndpointByRange(TextPatternRangeEndpoint.End,r,TextPatternRangeEndpoint.Start);
            int start=prefix.GetText(257).Length;
            int end=start+r.GetText(257).Length;
            fingerprint=HashCode.Combine(value,start,end);
            return Query(value,start,end,keys,out whole);
        }
        return FromValue(field,keys,out whole,out fingerprint);
    }

    static string? FromValue(AutomationElement field,Burst keys,out bool whole,out int fingerprint)
    {
        whole=false;
        fingerprint=0;
        // ValuePattern has no caret. Never assume a position inside existing text.
        if(!field.TryGetCurrentPattern(ValuePattern.Pattern,out var raw)) return null;
        var data=((ValuePattern)raw).Current;
        if(data.IsReadOnly) return null;
        var full=data.Value;
        if(full.Length!=keys.Count || full.Length<3 || !full.All(c=>char.IsLetter(c)||c==' ')) return null;
        var typed=Query(full,full.Length,full.Length,keys,out _);
        fingerprint=full.GetHashCode();
        whole=true;
        return typed;
    }
}
