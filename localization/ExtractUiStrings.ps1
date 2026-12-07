# Lists every Japanese string literal in src/*.cs (excluding the localization layer) as "index<TAB>text".
# Escapes are decoded; newlines are written as \n. Regex-like literals (patterns) are skipped.
param([string]$Out = (Join-Path $PSScriptRoot 'ui-strings.tsv'))
$root = Split-Path $PSScriptRoot -Parent
Add-Type -TypeDefinition @'
using System;using System.Collections.Generic;using System.Text;
public static class CsLiterals {
 public static List<string> Read(string s){
  var list=new List<string>();int i=0;
  while(i<s.Length){char c=s[i];
   if(c=='/'&&i+1<s.Length&&s[i+1]=='/'){while(i<s.Length&&s[i]!='\n')i++;continue;}
   if(c=='/'&&i+1<s.Length&&s[i+1]=='*'){int e=s.IndexOf("*/",i+2);i=e<0?s.Length:e+2;continue;}
   if(c=='\''){i++;while(i<s.Length&&s[i]!='\''){if(s[i]=='\\')i++;i++;}i++;continue;}
   bool verbatim=(c=='@'&&i+1<s.Length&&s[i+1]=='"')||(c=='$'&&i+2<s.Length&&s[i+1]=='@'&&s[i+2]=='"');
   if(verbatim){i=s.IndexOf('"',i)+1;var b=new StringBuilder();while(i<s.Length){if(s[i]=='"'){if(i+1<s.Length&&s[i+1]=='"'){b.Append('"');i+=2;continue;}i++;break;}b.Append(s[i++]);}list.Add(b.ToString());continue;}
   if(c=='"'){i++;var b=new StringBuilder();while(i<s.Length&&s[i]!='"'){if(s[i]=='\\'&&i+1<s.Length){char n=s[i+1];if(n=='n')b.Append('\n');else if(n=='r')b.Append('\r');else if(n=='t')b.Append('\t');else if(n=='u'&&i+5<s.Length){b.Append((char)Convert.ToInt32(s.Substring(i+2,4),16));i+=4;}else b.Append(n);i+=2;continue;}b.Append(s[i++]);}i++;list.Add(b.ToString());continue;}
   i++;}
  return list;}
}
'@
$seen = New-Object 'System.Collections.Generic.HashSet[string]'
$list = New-Object System.Collections.Generic.List[string]
foreach ($f in Get-ChildItem (Join-Path $root 'src') -Filter *.cs | Sort-Object Name) {
  if ($f.Name -in @('ThaiLocalization.cs','UiLocalization.cs')) { continue }
  foreach ($v in [CsLiterals]::Read([IO.File]::ReadAllText($f.FullName))) {
    if ($v -notmatch '[぀-ヿ一-鿿！-～]') { continue }
    if ($v -match '^\^|\$$|\\d|\(\?|\[0-9|\\\\') { continue }
    if ($seen.Add($v)) { $list.Add($v) }
  }
}
$lines = for ($i = 0; $i -lt $list.Count; $i++) { "$i`t" + ($list[$i] -replace "`r", '' -replace "`n", '\n' -replace "`t", '\t') }
[IO.File]::WriteAllLines($Out, $lines, (New-Object Text.UTF8Encoding($false)))
"$($list.Count) strings -> $Out"
