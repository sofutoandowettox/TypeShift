// Only retain a fingerprint of a prefix already converted by TypeShift.
readonly record struct ConvertedPrefix(int Length,int Hash)
{
    internal static ConvertedPrefix Of(string word) =>
        word.Length is >=3 and <=14 && word.All(char.IsLetter) ? new(word.Length,word.GetHashCode()) : default;
    internal bool Matches(string word) => Length>0 && word.Length>=Length &&
        string.GetHashCode(word.AsSpan(0,Length))==Hash;
}

static class Typo
{
    const string English="qwertyuiop[]asdfghjkl;'zxcvbnm,.";
    const string Russian="йцукенгшщзхъфывапролджэячсмитьбю";
    static int Row(int i)=>i<12 ? 0 : i<23 ? 1 : 2;
    static int X(int i)=>i<12 ? 4*i : i<23 ? 4*(i-12)+1 : 4*(i-23)+3;
    static bool Near(int a,int b)=>Math.Abs(Row(a)-Row(b))<=1 && Math.Abs(X(a)-X(b))<=4;

    // Keep established same-length corrections ahead of more speculative edits.
    static string? Candidate(string target,bool veto=false)
    {
        string alpha=target[0]>='Ё'?Russian:English;
        var chars=target.ToLowerInvariant().ToCharArray();
        int best=0,second=0;
        string? found=null;
        void Check(int weight)
        {
            string value=new(chars);
            int count=Layout.Frequency(value);
            if(count==0) return;
            int score=count*weight;
            if(score>best) { second=best; best=score; found=value; }
            else second=Math.Max(second,score);
        }
        for(int i=0;i<chars.Length;i++)
        {
            char old=chars[i];
            int index=alpha.IndexOf(old);
            if(index<0) return null;
            if(i+1<chars.Length && old!=chars[i+1])
            {
                (chars[i],chars[i+1])=(chars[i+1],chars[i]);
                Check(4);
                (chars[i],chars[i+1])=(chars[i+1],chars[i]);
            }
            for(int j=0;j<alpha.Length;j++)
            {
                if(j==index || !char.IsLetter(alpha[j])) continue;
                bool near=Near(index,j);
                if(!near && (i!=chars.Length-1 || chars.Length<6)) continue;
                chars[i]=alpha[j];
                Check(near?3:1);
            }
            chars[i]=old;
            if(veto && found!=null) return found;
        }
        if(found==null || best<15000 || best<4L*second)
        {
            string lower=target.ToLowerInvariant();
            int competing=best;
            best=second=0;
            found=null;
            void Consider(string value,int weight)
            {
                int score=Layout.Frequency(value)*weight;
                if(score>best) { second=best; best=score; found=value; }
                else second=Math.Max(second,score);
            }
            // Skip equivalent edits inside repeated runs, e.g. helloo -> hello.
            if(lower.Length>5)
                for(int i=0;i<lower.Length;i++)
                {
                    if(i>0 && lower[i]==lower[i-1]) continue;
                    Consider(lower.Remove(i,1),i+1<lower.Length && lower[i]==lower[i+1]?6:2);
                }
            if(lower.Length<14 && (!veto || found==null))
                for(int i=0;i<=lower.Length;i++)
                {
                    foreach(char c in alpha)
                    {
                        if(!char.IsLetter(c) || i>0 && lower[i-1]==c) continue;
                        Consider(lower.Insert(i,c.ToString()),2);
                    }
                    if(veto && found!=null) return found;
                }
            if(veto) return found;
            if(found==null || best<6000 || best<4L*Math.Max(competing,second)) return null;
        }
        return char.IsUpper(target[0]) ? char.ToUpperInvariant(found[0])+found[1..] : found;
    }

    internal static string? Correct(string word,ConvertedPrefix prefix,bool switching)
    {
        if(word.Length is <5 or >14 || !word.All(Layout.IsKey) || !word.All(char.IsLetter) ||
            word.Skip(1).Any(char.IsUpper) || Layout.Has(word)) return null;
        bool converted=prefix.Matches(word);
        bool ru=word[0]>='Ё';
        string target;
        if(converted)
            target=new(word.Select(c=>(c>='Ё')==ru ? c : Layout.Flip(c.ToString())[0]).ToArray());
        else
        {
            if(word.Any(c=>(c>='Ё')!=ru)) return null;
            target=Layout.Flip(word);
        }
        if(Layout.Has(target) || Personal.Protected(target)) return null;
        var result=target.All(char.IsLetter) ? Candidate(target) : null;
        // A speculative insertion in the input language must not veto an
        // established substitution or transposition in the other layout.
        if(!converted && (switching || result!=null) && Candidate(word,true) is string source &&
            (source.Length==word.Length || result?.Length!=word.Length)) return switching ? word : null;
        return result;
    }
}
