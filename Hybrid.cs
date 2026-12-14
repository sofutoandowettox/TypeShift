using System.IO;
using System.Reflection;

// Same physical-key alphabet and row order as train.py. Positive scores favor RU.
static class Hybrid
{
    const int K=34, H=16;
    static readonly float[] model=Load();
    static float[] Load()
    {
        using var s=Assembly.GetExecutingAssembly().GetManifestResourceStream("LanguageFix.hybrid.bin")!;
        var data=new float[K*K*H+2*H+K*K*K];
        s.ReadExactly(System.Runtime.InteropServices.MemoryMarshal.AsBytes(data.AsSpan()));
        return data;
    }
    internal static (double Neural,double Trigram) Score(string word)
    {
        Span<float> hidden=stackalloc float[H];
        hidden.Clear();
        int a=0,b=0;
        double tri=0;
        const int bias=K*K*H;
        foreach(char ch in word)
        {
            int c=Layout.KeyIndex(ch);
            if(c<=0) return default;
            int offset=(b*K+c)*H;
            for(int j=0;j<H;j++) hidden[j]+=model[offset+j];
            tri+=model[bias+2*H+(a*K+b)*K+c];
            a=b;
            b=c;
        }
        double net=0,scale=1/Math.Sqrt(Math.Max(1,word.Length));
        for(int j=0;j<H;j++) net+=Math.Tanh(hidden[j]*scale+model[bias+j])*model[bias+H+j];
        return (net,tri);
    }

    internal static int Context(string text)
    {
        int vote=0;
        foreach(var word in text.Split((char[]?)null,StringSplitOptions.RemoveEmptyEntries).TakeLast(3))
            vote=Advance(vote,word);
        return vote;
    }

    internal static int Advance(int context,string word)
    {
        if(word.Length==0 || !word.All(char.IsLetter)) return context;
        return Math.Clamp(context+(word[0]>='Ё'?1:-1),-3,3);
    }
}
