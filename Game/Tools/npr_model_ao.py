# SPDX-License-Identifier: GPL-3.0-or-later
bl_info = {
    "name": "NPR Bake - Model AO",
    "description": "Batch self-occlusion maps from selected mesh objects with an existing UV0",
    "author": "NPR Bake Kit",
    "version": (1, 0, 0),
    "blender": (4, 5, 0),
    "location": "3D View > Sidebar > NPR Bake",
    "category": "Object",
}
import bpy
import os
import math
from pathlib import Path
from bpy.props import StringProperty, FloatProperty, IntProperty, EnumProperty, PointerProperty

def free_path(folder, name):
    stem = bpy.path.clean_name(name).strip(" .")[:85] or "mesh"
    dest = folder / (stem + "_AO.png")
    i = 1
    while dest.exists():
        dest = folder / (stem + "_AO_%03d.png" % i)
        i += 1
    return dest

def bake_one(context, src, folder, size, samples, fraction, margin):
    # A private scene and mesh keep overrides, nodes, UV selections and materials off the original.
    mesh = image = mat = dup = scene = None
    try:
        dg = context.evaluated_depsgraph_get()
        evaluated = src.evaluated_get(dg)
        matrix = evaluated.matrix_world.copy()
        matrix.translation = (0, 0, 0)
        mesh = bpy.data.meshes.new_from_object(evaluated, preserve_all_data_layers=True, depsgraph=dg)
        if not mesh or not len(mesh.polygons) or not len(mesh.uv_layers):
            raise ValueError("缺少网格或 UV0，请先展开第一套 UV")
        mesh.transform(matrix)
        if matrix.to_3x3().determinant() < 0:
            mesh.flip_normals()
        mesh.update()
        uv = mesh.uv_layers[0]
        mesh.uv_layers.active_index = 0
        uv.active_render = True
        coords = [d.uv.copy() for d in uv.data]
        if any(not math.isfinite(v) or v < -0.0001 or v > 1.0001 for pair in coords for v in pair):
            raise ValueError("第一套 UV 超出 0–1 范围，暂不支持平铺或 UDIM")
        mesh.calc_loop_triangles()
        area = 0.0
        for tri in mesh.loop_triangles:
            a,b,c = (coords[i] for i in tri.loops)
            area += abs((b.x-a.x)*(c.y-a.y)-(c.x-a.x)*(b.y-a.y))*0.5
        if area < 1e-7 or area > 1.0002:
            raise ValueError("第一套 UV 面积异常，请检查重叠或退化")
        extent = max(max(v.co[j] for v in mesh.vertices)-min(v.co[j] for v in mesh.vertices) for j in range(3))
        if extent < 1e-7:
            raise ValueError("模型尺寸过小")
        scene = bpy.data.scenes.new("NPR_Temporary_AO")
        scene.render.engine = 'CYCLES'
        scene.cycles.device = 'CPU'
        scene.cycles.samples = 1
        scene.cycles.use_denoising = False
        scene.cycles.use_adaptive_sampling = False
        scene.render.bake.use_selected_to_active = False
        scene.render.bake.use_clear = True
        dup = bpy.data.objects.new("NPR_AO_Work", mesh)
        scene.collection.objects.link(dup)
        mat = bpy.data.materials.new("NPR_AO_Work")
        mat.use_nodes = True
        mesh.materials.clear()
        mesh.materials.append(mat)
        for p in mesh.polygons:
            p.material_index = 0
        image = bpy.data.images.new("NPR_AO_Work",width=size,height=size,alpha=False,float_buffer=False,is_data=True)
        image.colorspace_settings.name = 'Non-Color'
        tree = mat.node_tree
        tree.nodes.clear()
        dest = tree.nodes.new('ShaderNodeOutputMaterial')
        emit = tree.nodes.new('ShaderNodeEmission')
        ao = tree.nodes.new('ShaderNodeAmbientOcclusion')
        ao.only_local = True
        ao.samples = samples
        ao.inputs['Distance'].default_value = max(0.000001, extent*fraction)
        tree.links.new(ao.outputs['AO'], emit.inputs['Color'])
        tree.links.new(emit.outputs[0], dest.inputs['Surface'])
        target = tree.nodes.new('ShaderNodeTexImage')
        target.image = image
        tree.nodes.active = target
        target.select = True
        vl = scene.view_layers[0]
        vl.update()
        vl.objects.active = dup
        dup.select_set(True,view_layer=vl)
        with context.temp_override(scene=scene,view_layer=vl,object=dup,active_object=dup,
                                   selected_objects=[dup],selected_editable_objects=[dup]):
            result = bpy.ops.object.bake(type='EMIT', target='IMAGE_TEXTURES', uv_layer=uv.name,
                use_clear=True, use_selected_to_active=False, margin=margin, margin_type='EXTEND')
            if 'FINISHED' not in result:
                raise RuntimeError("Cycles 烘焙取消")
        path = free_path(folder,src.name)
        image.filepath_raw = str(path)
        image.file_format = 'PNG'
        image.save()
        if not path.is_file() or path.stat().st_size == 0:
            raise RuntimeError("无法保存输出")
        return path
    finally:
        if dup is not None: bpy.data.objects.remove(dup,do_unlink=True)
        if scene is not None: bpy.data.scenes.remove(scene)
        if mesh is not None: bpy.data.meshes.remove(mesh)
        if mat is not None: bpy.data.materials.remove(mat)
        if image is not None: bpy.data.images.remove(image)

class NPRBAKE_Settings(bpy.types.PropertyGroup):
    folder: StringProperty(name="输出目录",subtype='DIR_PATH',default="//NPR_AO/")
    size: EnumProperty(name="分辨率",items=[(str(i),str(i),"") for i in (256,512,1024,2048,4096)],default='512')
    samples: IntProperty(name="采样数",default=32,min=4,max=128)
    radius: FloatProperty(name="半径 / 最长边",min=0.005,max=0.8,default=0.12,precision=3)
    margin: IntProperty(name="扩边像素",min=0,max=64,default=8)

class NPRBAKE_OT_batch(bpy.types.Operator):
    bl_idname = "nprbake.model_ao"
    bl_label = "为选中模型分别烘焙 AO"
    bl_description = "每个物体一张灰度图。使用第一个 UV，不修改原材质或原网格"
    @classmethod
    def poll(cls,context):
        return context.mode == 'OBJECT' and any(o.type=='MESH' for o in context.selected_objects)
    def execute(self,context):
        st = context.scene.nprbake_options
        if not st.folder or (st.folder.startswith("//") and not bpy.data.filepath):
            self.report({'ERROR'},"请先选绝对输出目录，或保存 blend 文件后使用相对目录")
            return {'CANCELLED'}
        folder = Path(bpy.path.abspath(st.folder)).resolve()
        try: folder.mkdir(parents=True,exist_ok=True)
        except OSError as e:
            self.report({'ERROR'},str(e))
            return {'CANCELLED'}
        sources = [o for o in context.selected_objects if o.type=='MESH']
        ok=0
        wm=context.window_manager
        wm.progress_begin(0,len(sources))
        try:
            for i,src in enumerate(sources):
                try:
                    p=bake_one(context,src,folder,int(st.size),st.samples,st.radius,st.margin)
                    print("[NPR Bake]",p)
                    ok+=1
                except Exception as exc:
                    self.report({'WARNING'},src.name+" | "+str(exc))
                wm.progress_update(i+1)
        finally: wm.progress_end()
        self.report({'INFO'} if ok else {'WARNING'},"完成 %d / %d，目录 %s"%(ok,len(sources),folder))
        return {'FINISHED'} if ok else {'CANCELLED'}

class NPRBAKE_PT_panel(bpy.types.Panel):
    bl_idname = "NPRBAKE_PT_panel"
    bl_label = "模型 AO 贴图"
    bl_space_type='VIEW_3D'
    bl_region_type='UI'
    bl_category="NPR Bake"
    def draw(self,context):
        panel = self.layout
        st=context.scene.nprbake_options
        panel.label(text="仅支持第一套 UV，要求在 0–1 内且无重叠")
        for prop in ("folder","size","samples","radius","margin"):
            panel.prop(st,prop)
        panel.operator("nprbake.model_ao")
        panel.label(text="每个物体单独计算。输出 PNG，不改原材质")

classes=(NPRBAKE_Settings,NPRBAKE_OT_batch,NPRBAKE_PT_panel)
def register():
    for cl in classes:bpy.utils.register_class(cl)
    bpy.types.Scene.nprbake_options=PointerProperty(type=NPRBAKE_Settings)
def unregister():
    del bpy.types.Scene.nprbake_options
    for cl in reversed(classes):bpy.utils.unregister_class(cl)
if __name__ == "__main__":
    register()
