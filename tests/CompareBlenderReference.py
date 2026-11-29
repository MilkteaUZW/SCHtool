"""Run with Blender 4.2 --background --factory-startup --python this.py -- probe.json addon.py sample.mot.
Executes the user's reference importer unchanged, then compares world-space
bone transforms against BrawlLib's actually applied CHR0, not just key values.
The reference scene uses 10 Blender units / MDL0 unit; its /10 MOT conversion
therefore corresponds to centimetres (/100) in native MDL0 coordinates.
"""
import bpy, sys, json, importlib.util, math
from mathutils import Matrix, Euler, Vector

probe_path, addon_path, mot_path = sys.argv[sys.argv.index('--') + 1:]
with open(probe_path, encoding='utf-8') as f:
    probe = json.load(f)
spec = importlib.util.spec_from_file_location('reference', addon_path)
reference = importlib.util.module_from_spec(spec)
spec.loader.exec_module(reference)
bpy.ops.object.select_all(action='SELECT')
bpy.ops.object.delete(use_global=False)
arm = bpy.data.armatures.new('SCH reference skeleton')
obj = bpy.data.objects.new('SCH', arm)
bpy.context.collection.objects.link(obj)
bpy.context.view_layer.objects.active = obj
obj.select_set(True)
bpy.ops.object.mode_set(mode='EDIT')
world = {}
for bone in probe['skeleton']:
    local = Matrix.LocRotScale(Vector(bone['position'])*10,
        Euler([math.radians(v) for v in bone['rotation']], 'XYZ').to_quaternion(), Vector(bone['scale']))
    world[bone['name']] = world[bone['parent']] @ local if bone['parent'] else local
    edit = arm.edit_bones.new(bone['name'])
    edit.length = 1
    edit.matrix = world[bone['name']]
    if bone['parent']:
        edit.parent = arm.edit_bones[bone['parent']]
bpy.ops.object.mode_set(mode='POSE')
with open(mot_path, 'rb') as f:
    mot = reference.MOTFile()
    mot.parse(f)
error = 0
checks = 0
for clip_id in sorted({s['clip'] for s in probe['samples']}):
    options = type('Options', (), {'read_SaveFakeUser': False})()
    reference.import_mot_action(options, bpy.context, 'reference_'+str(clip_id), mot.entries[clip_id], 60, False)
    for sample in (s for s in probe['samples'] if s['clip'] == clip_id):
        # The add-on inserts a dummy rest key at -1 and starts preview at 1.
        # Native playback clamps before the first real key instead.
        if sample['frame'] == 0:
            continue
        bpy.context.scene.frame_set(sample['frame'])
        bpy.context.view_layer.update()
        for bone in sample['bones']:
            matrix = obj.pose.bones[bone['name']].matrix.copy()
            # Unit directions, as well as origins, catch twisted limbs even
            # when their end positions happen to coincide.
            expected = [(matrix @ Vector(p))/10 for p in ((0,0,0),(10,0,0),(0,10,0),(0,0,10))]
            diff = max((Vector(p)-q).length for p,q in zip(bone['points'], expected))
            error = max(error, diff)
            checks += 1
            if diff > .0002:
                raise AssertionError(f'clip={clip_id} frame={sample["frame"]} bone={bone["name"]} error={diff} actual={bone["points"]} expected={list(map(list,expected))}')
print(f'PASS Blender reference: {checks} world bone transforms, max point error={error:.9g} MDL0 units')
