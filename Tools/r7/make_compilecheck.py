# -*- coding: utf-8 -*-
"""Build a standalone compile-check csproj for Assets/Scripts (Game asmdef) using Unity's generated references."""
import os
import re

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
SRC = os.path.join(ROOT, "Assembly-CSharp.csproj")
OUT_DIR = os.path.join(ROOT, "_r7verify", "compilecheck")
OUT = os.path.join(OUT_DIR, "CompileCheck.csproj")
SKIP = ("Game.dll", "Assembly-CSharp.dll", "Assembly-CSharp-Editor.dll", "TestKit.dll", "Tests.")

DEFINES = ("UNITY_2022_3_27;UNITY_2022_3;UNITY_2022;UNITY_2021_3_OR_NEWER;UNITY_2022_3_OR_NEWER;UNITY_64;UNITY_EDITOR;UNITY_EDITOR_64;UNITY_EDITOR_WIN;"
           "UNITY_STANDALONE_WIN;UNITY_STANDALONE;UNITY_STANDALONE_WIN64;ENABLE_LEGACY_INPUT_MANAGER;ENABLE_TEXTURE_STREAMING;NET_STANDARD_2_1;"
           "NETSTANDARD2_1;NET_STANDARD;DEBUG;TRACE;UNITY_ASSERTIONS;ENABLE_MONO;ENABLE_SPRITES;ENABLE_AUDIO;ENABLE_PHYSICS;ENABLE_UNITYEVENTS;"
           "UNITY_INCLUDE_TESTS;CSHARP_7_OR_LATER;CSHARP_7_3_OR_NEWER;ENABLE_PROFILER")


def main():
    os.makedirs(OUT_DIR, exist_ok=True)
    s = open(SRC, encoding="utf-8").read()
    refs = re.findall(r'\s*<Reference Include="([^"]+)">\s*<HintPath>([^<]+)</HintPath>\s*</Reference>', s)
    base = os.path.dirname(SRC)
    ref_xml = []
    seen = set()
    for name, p in refs:
        ap = os.path.normpath(p if os.path.isabs(p) else os.path.join(base, p))
        if os.path.basename(ap).startswith(SKIP):
            continue
        if ap in seen or not os.path.exists(ap):
            continue
        seen.add(ap)
        ref_xml.append('    <Reference Include="%s"><HintPath>%s</HintPath></Reference>' % (name, ap))
    # add every script assembly (UI, TMP, packages) not already referenced
    sa = os.path.join(ROOT, "Library", "ScriptAssemblies")
    if os.path.isdir(sa):
        for f in sorted(os.listdir(sa)):
            if not f.endswith(".dll"):
                continue
            if f in ("Game.dll", "Assembly-CSharp.dll", "Assembly-CSharp-Editor.dll", "TestKit.dll") or f.startswith("Tests."):
                continue
            ap = os.path.join(sa, f)
            if ap in seen:
                continue
            seen.add(ap)
            ref_xml.append('    <Reference Include="%s"><HintPath>%s</HintPath></Reference>' % (f[:-4], ap))
    # extra engine modules from editor install
    unity_managed = r"D:\software\unity\2022.3.27f1c1\Editor\Data\Managed"
    for sub in ("UnityEngine",):
        d = os.path.join(unity_managed, sub)
        if os.path.isdir(d):
            for f in sorted(os.listdir(d)):
                if f.endswith(".dll") and f.startswith("UnityEngine") and f not in seen:
                    ap = os.path.join(d, f)
                    seen.add(ap)
                    ref_xml.append('    <Reference Include="%s"><HintPath>%s</HintPath></Reference>' % (f[:-4], ap))
    for f in ("UnityEditor.dll", "UnityEditor.CoreModule.dll"):
        ap = os.path.join(unity_managed, f)
        if os.path.exists(ap) and ap not in seen:
            seen.add(ap)
            ref_xml.append('    <Reference Include="%s"><HintPath>%s</HintPath></Reference>' % (f[:-4], ap))
    sources = []
    for cur, dirs, files in os.walk(os.path.join(ROOT, "Assets", "Scripts")):
        dirs[:] = [d for d in dirs if d != "Editor"]
        for f in files:
            if f.endswith(".cs"):
                sources.append(os.path.join(cur, f))
    comp_xml = ['    <Compile Include="%s" />' % p for p in sorted(sources)]
    # analyzer lines from original
    analyzers = re.findall(r'\s*<Analyzer Include="([^"]+)" />', s)
    an_xml = ['    <Analyzer Include="%s" />' % a for a in analyzers if os.path.exists(a)]
    proj = """<Project ToolsVersion="Current">
  <Import Project="Sdk.props" Sdk="Microsoft.NET.Sdk" />
  <PropertyGroup>
    <BaseIntermediateOutputPath>%s</BaseIntermediateOutputPath>
    <IntermediateOutputPath>$(BaseIntermediateOutputPath)</IntermediateOutputPath>
    <GenerateAssemblyInfo>false</GenerateAssemblyInfo>
    <EnableDefaultItems>false</EnableDefaultItems>
    <AppendTargetFrameworkToOutputPath>false</AppendTargetFrameworkToOutputPath>
    <LangVersion>9.0</LangVersion>
    <Configuration Condition=" '$(Configuration)' == '' ">Debug</Configuration>
    <Platform Condition=" '$(Platform)' == '' ">AnyCPU</Platform>
    <OutputType>Library</OutputType>
    <AssemblyName>CompileCheck</AssemblyName>
    <TargetFramework>netstandard2.1</TargetFramework>
    <DefineConstants>%s</DefineConstants>
    <NoWarn>0169;USG0001;0108;0618;0219;0414;0168;0162</NoWarn>
    <AllowUnsafeBlocks>true</AllowUnsafeBlocks>
    <OutputPath>%s</OutputPath>
  </PropertyGroup>
  <ItemGroup>
%s
  </ItemGroup>
  <ItemGroup>
%s
  </ItemGroup>
  <ItemGroup>
%s
  </ItemGroup>
  <Import Project="Sdk.targets" Sdk="Microsoft.NET.Sdk" />
</Project>
""" % (os.path.join(OUT_DIR, "obj"), DEFINES, os.path.join(OUT_DIR, "bin"), "\n".join(comp_xml), "\n".join(ref_xml), "\n".join(an_xml))
    open(OUT, "w", encoding="utf-8").write(proj)
    print("sources=%d refs=%d -> %s" % (len(sources), len(ref_xml), OUT))


if __name__ == "__main__":
    main()
