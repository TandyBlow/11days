# -*- coding: utf-8 -*-
import io
p = 'D:/others/TapTapGameJam/11days_U6_R11/Assets/Editor/Day10R7/R7BuildTool.cs'
s = io.open(p, encoding='utf-8').read()
old = '        WriteR115Launchers(dir, exe);\n        Debug.Log("[R7Build] launchers written to " + dir);'
new = '        WriteR115Launchers(dir, exe);\n        WriteR116Launchers(dir, exe);\n        Debug.Log("[R7Build] launchers written to " + dir);'
assert old in s
s = s.replace(old, new)
anchor = '    static void WriteR114Launchers(string dir, string exe)'
assert anchor in s
method = '''    static void WriteR116SeedEntry(string dir, string exe, string seedName, string profile, string batName)
    {
        File.WriteAllText(Path.Combine(dir, batName),
            "@echo off\\r\\nchcp 65001 >nul\\r\\ncd /d \\"%~dp0\\"\\r\\n"
            + "set \\"SEED=%~dp0R11.6试玩存档\\\\" + seedName + "\\"\\r\\n"
            + "set \\"PROF=%~dp0R11.6试玩存档\\\\" + profile + "\\"\\r\\n"
            + "if not exist \\"%SEED%\\\\savegame.json\\" (\\r\\n  echo 缺少存档种子\\r\\n  pause\\r\\n  exit /b 1\\r\\n)\\r\\n"
            + "if exist \\"%PROF%\\" rmdir /s /q \\"%PROF%\\"\\r\\n"
            + "mkdir \\"%PROF%\\"\\r\\n"
            + "copy /y \\"%SEED%\\\\savegame.json\\" \\"%PROF%\\\\savegame.json\\" >nul\\r\\n"
            + "if exist \\"%SEED%\\\\savegame.json.bak\\" copy /y \\"%SEED%\\\\savegame.json.bak\\" \\"%PROF%\\\\savegame.json.bak\\" >nul\\r\\n"
            + "if exist \\"%SEED%\\\\ngplus.unlocked\\" copy /y \\"%SEED%\\\\ngplus.unlocked\\" \\"%PROF%\\\\ngplus.unlocked\\" >nul\\r\\n"
            + "start \\"\\" \\"%~dp0" + exe + "\\" -savedir \\"%PROF%\\"\\r\\n", new UTF8Encoding(false));
    }

    static void WriteR116Launchers(string dir, string exe)
    {
        string root = Path.GetDirectoryName(Application.dataPath);
        string profileRoot = Path.Combine(dir, "R11.6试玩存档");
        Directory.CreateDirectory(profileRoot);
        string[,] seeds =
        {
            { "dense", "seed_dense" },
            { "showcase", "seed_showcase" },
        };
        for (int i = 0; i < seeds.GetLength(0); i++)
        {
            string src = Path.Combine(root, "_r116", "seeds", seeds[i, 0]);
            string seed = Path.Combine(profileRoot, seeds[i, 1]);
            if (!Directory.Exists(src)) continue;
            Directory.CreateDirectory(seed);
            foreach (string n in new[] { "savegame.json", "savegame.json.bak", "ngplus.unlocked" })
                if (File.Exists(Path.Combine(src, n))) File.Copy(Path.Combine(src, n), Path.Combine(seed, n), true);
        }
        WriteBat(dir, "启动R11.6正式游戏.bat", exe, "");
        File.WriteAllText(Path.Combine(dir, "试玩R11.6全新存档.bat"),
            "@echo off\\r\\nchcp 65001 >nul\\r\\ncd /d \\"%~dp0\\"\\r\\n"
            + "set \\"PROF=%~dp0R11.6试玩存档\\\\R11.6试玩_全新存档\\"\\r\\n"
            + "if exist \\"%PROF%\\" rmdir /s /q \\"%PROF%\\"\\r\\n"
            + "mkdir \\"%PROF%\\"\\r\\n"
            + "start \\"\\" \\"%~dp0" + exe + "\\" -savedir \\"%PROF%\\"\\r\\n", new UTF8Encoding(false));
        File.WriteAllText(Path.Combine(dir, "试玩R11.6保留进度.bat"),
            "@echo off\\r\\nchcp 65001 >nul\\r\\ncd /d \\"%~dp0\\"\\r\\n"
            + "set \\"PROF=%~dp0R11.6试玩存档\\\\R11.6试玩_保留进度\\"\\r\\n"
            + "if not exist \\"%PROF%\\" mkdir \\"%PROF%\\"\\r\\n"
            + "start \\"\\" \\"%~dp0" + exe + "\\" -savedir \\"%PROF%\\"\\r\\n", new UTF8Encoding(false));
        File.WriteAllText(Path.Combine(dir, "试玩R11.6通关后.bat"),
            "@echo off\\r\\nchcp 65001 >nul\\r\\ncd /d \\"%~dp0\\"\\r\\n"
            + "set \\"PROF=%~dp0R11.6试玩存档\\\\R11.6试玩_通关后\\"\\r\\n"
            + "if exist \\"%PROF%\\" rmdir /s /q \\"%PROF%\\"\\r\\n"
            + "mkdir \\"%PROF%\\"\\r\\n"
            + "type nul > \\"%PROF%\\\\ngplus.unlocked\\"\\r\\n"
            + "start \\"\\" \\"%~dp0" + exe + "\\" -savedir \\"%PROF%\\"\\r\\n", new UTF8Encoding(false));
        WriteR116SeedEntry(dir, exe, "seed_dense", "R11.6试玩_高密度城镇", "试玩R11.6高密度城镇.bat");
        WriteR116SeedEntry(dir, exe, "seed_showcase", "R11.6试玩_新建筑展示", "试玩R11.6新建筑展示.bat");
        File.WriteAllText(Path.Combine(dir, "建筑占地检查R11.6.bat"),
            "@echo off\\r\\nchcp 65001 >nul\\r\\ncd /d \\"%~dp0\\"\\r\\n"
            + "set \\"PROF=%~dp0R11.6试玩存档\\\\R11.6试玩_建筑占地检查\\"\\r\\n"
            + "if not exist \\"%PROF%\\" mkdir \\"%PROF%\\"\\r\\n"
            + "start \\"\\" \\"%~dp0" + exe + "\\" -r115inspect -savedir \\"%PROF%\\"\\r\\n", new UTF8Encoding(false));
    }

'''
s = s.replace(anchor, method + anchor)
io.open(p, 'w', encoding='utf-8', newline='\n').write(s)
print('buildtool ok')
