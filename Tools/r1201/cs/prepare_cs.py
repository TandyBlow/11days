# -*- coding: utf-8 -*-
"""Stage a patched copy of Day10R7/Core under _r1201/cs_build and build the experiment runner."""
import os
import shutil
import subprocess
import sys

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__)))))
WORK = os.path.join(ROOT, "_r1201", "cs_build")
CORE_SRC = os.path.join(ROOT, "Assets", "Scripts", "Day10R7", "Core")
CS_SRC = os.path.join(ROOT, "Tools", "r1201", "cs")

PATCHES = [
    ("DestroySimulation.Flow.cs",
     "double dmg = Math.Min(rawDmg * wardMult, hpBefore);",
     "double dmg = Math.Min(rawDmg * wardMult * ExpHooks.BuildingDamageMult(bi), hpBefore);"),
    ("DestroySimulation.Flow.cs",
     "if (d.IsMarch) UpdateFountainAttacks(t);\n            CleanupDissipations(t);",
     "if (d.IsMarch) UpdateFountainAttacks(t);\n            ExpHooks.Tick(this, t);\n            CleanupDissipations(t);"),
    ("DestroySimulation.March.cs",
     "double dmg = Math.Min(Math.Max(0, cfg.attackDamage * d.fountainDamage), fountainHp);",
     "double dmg = Math.Min(Math.Max(0, cfg.attackDamage * d.fountainDamage) * ExpHooks.FountainDamageMult(), fountainHp);\n            dmg = ExpHooks.AbsorbFountainDamage(dmg);"),
]

CSPROJ = """<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <OutputType>Exe</OutputType>
    <TargetFramework>net10.0</TargetFramework>
    <LangVersion>9.0</LangVersion>
    <Nullable>disable</Nullable>
    <ImplicitUsings>disable</ImplicitUsings>
    <AssemblyName>BattleR1201</AssemblyName>
    <RootNamespace>R1201Battle</RootNamespace>
    <EnableDefaultCompileItems>false</EnableDefaultCompileItems>
  </PropertyGroup>
  <ItemGroup>
    <Compile Include="Runner.cs" />
    <Compile Include="ExpHooks.cs" />
    <Compile Include="Core/*.cs" />
  </ItemGroup>
</Project>
"""


def main():
    core_dst = os.path.join(WORK, "Core")
    if os.path.isdir(WORK):
        shutil.rmtree(WORK)
    os.makedirs(core_dst)
    for fn in sorted(os.listdir(CORE_SRC)):
        if fn.endswith(".cs"):
            shutil.copyfile(os.path.join(CORE_SRC, fn), os.path.join(core_dst, fn))
    for fn, old, new in PATCHES:
        p = os.path.join(core_dst, fn)
        t = open(p, encoding="utf-8").read()
        if old not in t:
            raise SystemExit("patch anchor missing in %s: %r" % (fn, old[:60]))
        t = t.replace(old, new, 1)
        open(p, "w", encoding="utf-8", newline="\n").write(t)
    for fn in ("ExpHooks.cs", "Runner.cs"):
        shutil.copyfile(os.path.join(CS_SRC, fn), os.path.join(WORK, fn))
    open(os.path.join(WORK, "BattleR1201.csproj"), "w", encoding="utf-8", newline="\n").write(CSPROJ)
    r = subprocess.run(["dotnet", "build", "-c", "Release", "-o", os.path.join(WORK, "bin")],
                       cwd=WORK, capture_output=True, text=True, encoding="utf-8", errors="replace")
    print(r.stdout[-3000:])
    if r.returncode != 0:
        print(r.stderr[-3000:])
        raise SystemExit(r.returncode)
    dll = os.path.join(WORK, "bin", "BattleR1201.dll")
    print("built", dll, os.path.exists(dll))


if __name__ == "__main__":
    main()
