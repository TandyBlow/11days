"""Regenerate the visual review in place. Pass an optional review directory to mirror."""
from pathlib import Path
import sys,shutil
root=Path(__file__).parent.resolve()
shutil.copyfile(root.parent/'R45R/00_source/concept.png',root/'concept.png')
images=set()
def pic(key):
    name=key+'.png'
    assert (root/name).is_file(),name
    images.add(name)
    return name
def gallery(title,*entries):
    result='<h2>'+title+'</h2><section>'
    for item in entries:
        key,caption=item.split(' ',1)
        path=pic(key)
        result+=f'<figure><a target="_blank" href="{path}"><img loading="lazy" src="{path}" alt="{caption}"></a><figcaption>{caption}</figcaption></figure>'
    return result+'</section>'
page="""<!doctype html><html lang="zh"><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1">
<title>第十一日 · 岛屿评审</title>
<style>
body{margin:auto;padding:4vw;max-width:1600px;background:#12272e;color:#fff2d6;font:16px/1.7 system-ui}
h1{font-size:clamp(28px,4vw,60px);margin:10px 0}h2{margin:2.5em 0 .8em;color:#f7c782}
section{display:grid;grid-template-columns:repeat(2,minmax(0,1fr));gap:25px}@media(max-width:700px){section{grid-template-columns:1fr}}
figure{margin:0;position:relative}figcaption{padding:.55em 0}img{width:100%;display:block}
input{width:60%;accent-color:#ffcc80}small{color:#9adaca;letter-spacing:3px}p{max-width:56em}
</style>
<small>11 DAYS　 /　 STRATA　 09</small><h1>岛屿地貌评审</h1>
<p>沿西侧沙滩进入村庄，左侧双层岩脊在北峰汇合，向东逐级降低。当前模型保留玩家的建筑和农田用地。点击图片可打开大图。</p>"""
page+=gallery('原画与同机位','concept 概念原画 · 1348 × 1167','colour Blender · 岛屿与潮线')
page+='<h2>轮廓与体量</h2><label>调整原画透明度 <input type="range" value="50" oninput="document.getElementById(\'ref\').style.opacity=this.value/100"></label><section><figure><img src="colour.png"><img id="ref" style="position:absolute;top:0;opacity:.5" src="concept.png"><figcaption>叠图仅供比较</figcaption></figure><figure><a href="clay.png"><img src="clay.png"></a><figcaption>灰模 · 移除植被，保留水位</figcaption></figure></section>'
pic('clay')
from PIL import Image
Image.blend(Image.open(root/'colour.png').convert('RGB'),Image.open(root/'concept.png').convert('RGB'),.5).save(root/'overlay.png')
pic('overlay')
page+='<p><a style="color:#9adaca" href="overlay.png">打开 50% 叠图大图</a>　主要差异在东端岩角和西侧前坡草丛覆盖。叠图中的村庄仅来自原画。</p>'
page+=gallery('绕岛观察','plan 正俯视 · 北峰朝上','reverse 背面 · 西北岩层','north 从北向南 · 隐藏海水','south 从南向北 · 隐藏海水','westside 从西向东 · 含水下基底','eastside 从东向西 · 含水下基底')
page+=gallery('沿崖壁行走','west 西壁 · 沙滩入口与前后岩脊','summit 北壁 · 山谷转角','east 东壁 · 向海逐级跌落','cap 崖顶草丛与花簇','foot 崖脚接缝','strand 沙滩与草地','tip 南端礁石','dusk 改用东北方向光')
page+=gallery('Unity 实拍 · 编辑器播放模式','Unity/unity 原画正交机位 · 按 1','Unity/orbit 自由透视机位 · 按 3 后拖动或缩放','Unity/game16 开局机位 · 按 2 后按 F 查看占地，16∶9','Unity/village 相同镜头 · 窄幅时左侧农田部分出框','Unity/faceted 西侧接缝 · 法线调整前','Unity/detail 西侧接缝 · 当前版本')
page+='<p>实时网格共 216,159 个三角面。31 个地貌碰撞体覆盖台地和岩石。开局镜头沿用现有游戏构图，色块为布局检查工具。模型未替换正在开发的游戏场景。近景可见风格化折面，移动设备帧率尚未测量。</p>'
page+=gallery('经营区检查 · Blender 占地示意','Fit/buildable 可建设区边界与初始布局','Fit/gameplay 16∶9 开局取景 · 占地色块')
page+=gallery('历次方案','v1 第一版 · 斜层与海岸','v2 第二版 · 降低层理切深','v3 第三版 · 扩展岩脚','v4 第四版 · 首轮植被','v5 第五版 · 浅滩与浪花','v6 第六版 · 崖脚草簇与花叶','v7 第七版 · 沙草过渡','v8 第八版 · 尖礁和分段层理')
page+='</html>'
(root/'index.html').write_text(page,encoding='utf8')
if len(sys.argv)>1:
    dest=Path(sys.argv[1])
    dest.mkdir(exist_ok=True,parents=True)
    for path in sorted(images)+['index.html']:
        target=dest/path
        target.parent.mkdir(exist_ok=True,parents=True)
        shutil.copy2(root/path,target)
        assert target.read_bytes()==(root/path).read_bytes()
    print(len(images),'images verified')



