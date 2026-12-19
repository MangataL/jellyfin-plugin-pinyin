using Jellyfin.Plugin.Pinyin;

int count = 0;
void Check(bool condition, string test)
{
    if (!condition) throw new Exception(test);
    count++;
}
var full = new Transliterator(false, true, "重=zhong\n重庆=chong qing");
var abbr = new Transliterator(true, true, "重庆=chong qing");
Check(full.Convert("重庆森林") == "chongqingsenlin", "longest match");
Check(abbr.Convert("重庆森林") == "cqsl", "initials");
Check(full.Convert("进击的巨人") == "jinjidejuren", "normal");
Check(full.Convert("ABC 123") == null, "skip Latin");
Check(full.Convert("中国2026") == "zhongguo2026", "numbers");
Check(full.Convert(new string('中', 100))?.Length == 50, "length");
try { _ = new Transliterator(false, true, "重庆=aaa"); throw new Exception("invalid dictionary"); }
catch (ArgumentException) { count++; }
var history = new Change(null, "old");
Check(!Policy.MayWrite(Operation.Automatic, "manual", null, true), "protect old");
Check(Policy.MayWrite(Operation.Automatic, "old", history, true), "rename");
Check(!Policy.MayWrite(Operation.Fill, "old", history, false), "fill gaps only");
Check(!Policy.MayWrite(Operation.Restore, "manual", history, false), "preserve later edit");
Check(!Policy.MayWrite(Operation.Rebuild, null, history, true), "manual clearing");
Check(Policy.MayWrite(Operation.Restore, "old", history, true), "restore");
Check(Policy.MayWrite(Operation.Rebuild, "manual", null, false), "opt out");
Check(new Change("saved", "new", "old", true).Owns("old"), "recover interrupted save");
Console.WriteLine($"{count} checks passed");
