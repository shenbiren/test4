using System;
using System.IO;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEngine;
namespace Ningbo.Rain.Editor {
internal static class GardenGlyphs {
    static readonly Regex Forbidden=new Regex(
        @"左键|右键|中键|鼠标|键盘|空格|按键|点击|单击|双击|滚轮|键鼠|方向键|回车|快捷键|W\s*A\s*S\s*D|(?<![a-z])(?:pc|mouse|keyboard|spacebar|click|right-click|left-click)(?![a-z])",
        RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
    static readonly Font[] fonts=new Font[2];
    static readonly HashSet<string> checkedLines=new HashSet<string>();
    public static int DisplayedCount=>checkedLines.Count;
    static void CheckCopy(string value,string source){
        if(Forbidden.IsMatch(value))
            throw new InvalidOperationException("VR_COPY_FAIL "+source+" "+value);
    }
    // Check fully assembled text as well as the underlying literals. This
    // catches UI labels assembled from short fragments, including the end card.
    public static void CheckDisplayed(string value){
        if(string.IsNullOrEmpty(value)||!checkedLines.Add(value))return;
        CheckCopy(value,"runtime");
        foreach(var font in fonts)foreach(char c in value)
            if(!char.IsControl(c)&&!font.HasCharacter(c))
                throw new InvalidOperationException(font.name+" missing "+c+" in "+value);
    }
    public static void Check(){
        checkedLines.Clear();
        var glyphs=new SortedSet<char>("0123456789.-×⑥⑦");
        int literals=0;
        // Include every runtime literal, including all branches of formatted
        // calibration messages and all variants of the end card.
        foreach(var path in Directory.GetFiles("Assets/RainGarden/Runtime","*.cs",SearchOption.AllDirectories)){
            foreach(Match literal in Regex.Matches(File.ReadAllText(path),"\"((?:\\\\.|[^\"\\\\\\r\\n])*)\"")){
                string value=Regex.Unescape(literal.Groups[1].Value);
                CheckCopy(value,path);
                literals++;
                foreach(char c in value)if(!char.IsControl(c))glyphs.Add(c);
            }
        }
        if(literals==0)throw new InvalidOperationException("VR_COPY_FAIL runtime scripts missing");
        int index=0;
        foreach(string name in new[]{"GardenSans","GardenSerif"}){
            var font=fonts[index++]=Resources.Load<Font>(name);
            if(!font)throw new InvalidOperationException("Missing embedded font "+name);
            string missing="";
            foreach(char c in glyphs)if(!font.HasCharacter(c))missing+=c;
            if(missing.Length>0)throw new InvalidOperationException(name+" missing "+missing);
            Debug.Log($"GLYPHS_PASS {name} distinct={glyphs.Count}");
        }
        foreach(string line in new[]{"雨 落 之 后","感谢你与花园合奏","宁波植物园 · 食虫植物馆",
            "猪笼草与茅膏菜","瓶子草与捕虫堇","捕蝇草"})CheckDisplayed(line);
        Debug.Log($"VR_COPY_PASS runtimeLiterals={literals} forbidden=0 fonts={fonts.Length}");
    }
}
}
