UBCO MK-4 赛车：直接分好六组的真实模型
====================================

这次提供的是已经分组的 3D 模型，不是先运行 C# 才生成赛车。

最简单的 Unity 使用方式（无需 Blender，也无需插件）：
1. 解压压缩包，把 Assets/UBCO_MK4_SixGroups 整个复制到 Unity 项目的 Assets 中。
2. 打开 Models/MK4_6Groups.obj，将这个 OBJ 拖进场景。
3. 展开赛车模型的层级，应能看到六个命名的对象：
   01_Body
   02_Front_Wing
   03_Rear_Wing
   04_Wheels_Suspension
   05_Cockpit
   06_Safety
   如果模型导入器未自动拆分对象，可打开 OBJ 的 Import Settings，检查 Split Objects（不同 Unity 版本的位置可能不同）；
   或改为使用 Models/Individual_Groups 中六个 OBJ，将它们作为同一个父对象的子物体，Transform 统一为 (0,0,0)。
4. 如果材质只有灰色，查看模型 Materials 页签并将 Materials 目录下的材质重新匹配；将
   Textures/MK4_Livery_2048.png 指定给车身涂装材质的 Base Map。不同 Unity 渲染管线对 MTL 支持不同。
5. 为六个组分别添加 Collider 和 XR Simple Interactable，分别挂上信息卡事件。
   若导入器把 OBJ 变成不可直接编辑的模型 Prefab，右键模型实例，选择 Prefab > Unpack Completely，或新建父物体后展开修改。
6. 将整理好的对象从 Hierarchy 拖到 Project 保存为 Prefab，以后直接复用。

模型资产：
- Models/MK4_6Groups.obj：一个 Unity 原生 OBJ 文件，内部有 6 个顶级对象。
- Models/MK4_6Groups_Hierarchy.glb：一个 GLB 文件，六组父节点、67 个子网格、内嵌原贴图。
  GLB 导入 Unity 需安装支持 glTF/GLB 的插件（例如 glTFast）；用于查看层级与后续编辑。
- Models/Individual_Groups/：六个单独的 OBJ 文件，均使用同一原点，可按六组直接拖入场景。
- Textures/MK4_Livery_2048.png：保持原赛车车号和颜色的涂装贴图。
- SixGroupManifest.json：67 个网格到六组的完整映射清单。

右侧侧箱 Sidepod_Right 已采用你上传的修复版反向面片，以处理之前的面朝向错误。

注意：
- 本次是真正的几何资产重新组织，不是仅添加标签。
- 纹理和几何来自此前生成的简化赛车，不是官方 CAD 重建。
- 没有在你的 Unity 6 + Meta Quest 2 环境中实机验证，请先使用单个 OBJ 的最简单路径。
- 不建议把六组分别放在不同坐标：它们统一在原始赛车坐标系下对齐。
