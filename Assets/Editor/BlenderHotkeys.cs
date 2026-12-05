using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.EditorTools;
using UnityEditor.ShortcutManagement;
using UnityEngine;

public static class BlenderHotkeys
{
    const string ProfileId = "Blender";
    const string PB = "Main Menu/Tools/ProBuilder/";
    const ShortcutModifiers Ctrl = ShortcutModifiers.Action;
    const ShortcutModifiers Alt = ShortcutModifiers.Alt;
    const ShortcutModifiers Shift = ShortcutModifiers.Shift;
    const ShortcutModifiers None = ShortcutModifiers.None;

    static readonly (string id, KeyCode key, ShortcutModifiers mods)[] Bindings =
    {
        ("Main Menu/File/Build And Run", KeyCode.B, Ctrl | Alt),
        ("Main Menu/Edit/Frame Selected", KeyCode.KeypadPeriod, None),
        ("Main Menu/Edit/Deselect All", KeyCode.A, Alt),
        ("Main Menu/Edit/Select All", KeyCode.A, None),
        ("Main Menu/Edit/Duplicate", KeyCode.D, Shift),
        ("Tools/Toggle Pivot Orientation", KeyCode.X, Shift),

        ("Tools/Move", KeyCode.G, None),
        ("Tools/Rotate", KeyCode.R, None),
        ("Tools/Scale", KeyCode.S, None),

        ("Blender/Toggle Edit Mode", KeyCode.Tab, None),
        ("ProBuilder/Editor/Edit Vertices", KeyCode.Alpha1, None),
        ("ProBuilder/Editor/Edit Edges", KeyCode.Alpha2, None),
        ("ProBuilder/Editor/Edit Faces", KeyCode.Alpha3, None),

        (PB + "Geometry/Extrude", KeyCode.E, None),
        (PB + "Geometry/Insert Edge Loop", KeyCode.R, Shift),
        (PB + "Geometry/Bevel Edges", KeyCode.B, Ctrl),
        (PB + "Geometry/Bridge Edges", KeyCode.F, None),
        (PB + "Geometry/Fill Hole", KeyCode.F, Alt),
        (PB + "Geometry/Collapse Vertices", KeyCode.M, None),
        (PB + "Geometry/Smart Connect", KeyCode.J, None),
        (PB + "Geometry/Delete Faces", KeyCode.X, None),
        (PB + "Geometry/Conform Face Normals", KeyCode.N, Shift),

        ("Scene View/Set Front View", KeyCode.Keypad1, None),
        ("Scene View/Set Back View", KeyCode.Keypad1, Ctrl),
        ("Scene View/Set Right View", KeyCode.Keypad3, None),
        ("Scene View/Set Left View", KeyCode.Keypad3, Ctrl),
        ("Scene View/Set Top View", KeyCode.Keypad7, None),
        ("Scene View/Set Bottom View", KeyCode.Keypad7, Ctrl),
    };

    [MenuItem("Tools/Blender Hotkeys/Apply Blender Profile")]
    static void Apply()
    {
        var sm = ShortcutManager.instance;
        if (sm.activeProfileId == ProfileId)
            sm.activeProfileId = ShortcutManager.defaultProfileId;
        if (sm.GetAvailableProfileIds().Contains(ProfileId))
            sm.DeleteProfile(ProfileId);
        sm.CreateProfile(ProfileId);
        sm.activeProfileId = ProfileId;

        var available = new HashSet<string>(sm.GetAvailableShortcutIds());
        var missing = new List<string>();
        var applied = new List<string>();
        foreach (var b in Bindings)
        {
            if (!available.Contains(b.id))
            {
                missing.Add(b.id);
                continue;
            }
            try
            {
                sm.RebindShortcut(b.id, new ShortcutBinding(new KeyCombination(b.key, b.mods)));
                applied.Add(b.id);
            }
            catch (Exception e)
            {
                missing.Add(b.id + " (" + e.Message + ")");
            }
        }

        var ours = new HashSet<string>(applied);
        var clashes = new List<string>();
        foreach (var id in applied)
        {
            var binding = sm.GetShortcutBinding(id);
            foreach (var other in available)
            {
                if (ours.Contains(other)) continue;
                if (sm.GetShortcutBinding(other).Equals(binding))
                    clashes.Add(binding + ": " + id + " <-> " + other);
            }
        }

        Debug.Log("[BlenderHotkeys] Profile '" + ProfileId + "' active, " + applied.Count + " bindings applied.");
        if (missing.Count > 0)
            Debug.LogWarning("[BlenderHotkeys] Not found:\n" + string.Join("\n", missing));
        if (clashes.Count > 0)
            Debug.LogWarning("[BlenderHotkeys] Same key also used by:\n" + string.Join("\n", clashes));
    }

    [MenuItem("Tools/Blender Hotkeys/Restore Unity Default Profile")]
    static void Restore()
    {
        ShortcutManager.instance.activeProfileId = ShortcutManager.defaultProfileId;
        Debug.Log("[BlenderHotkeys] Default profile active.");
    }

    [Shortcut("Blender/Toggle Edit Mode", typeof(SceneView))]
    static void ToggleEditMode()
    {
        if (ToolManager.activeContextType != typeof(GameObjectToolContext))
        {
            ToolManager.SetActiveContext<GameObjectToolContext>();
            return;
        }
        var ctx = Type.GetType("UnityEditor.ProBuilder.PositionToolContext, Unity.ProBuilder.Editor");
        if (ctx == null) return;
        if (!Selection.gameObjects.Any(g => g.GetComponent("ProBuilderMesh") != null)) return;
        ToolManager.SetActiveContext(ctx);
    }
}

[InitializeOnLoad]
static class BlenderShiftClickLoop
{
    static BlenderShiftClickLoop()
    {
        SceneView.beforeSceneGui += OnBeforeSceneGui;
    }

    static void OnBeforeSceneGui(SceneView view)
    {
        var e = Event.current;
        if (e.type != EventType.MouseDown || e.button != 0) return;
        if (!e.shift || e.control || e.alt || e.command) return;
        if (ShortcutManager.instance.activeProfileId != "Blender") return;
        if (ToolManager.activeContextType == null || ToolManager.activeContextType.Name != "PositionToolContext") return;

        var mode = UnityEditor.ProBuilder.ProBuilderEditor.selectMode;
        bool edge = (mode & (UnityEngine.ProBuilder.SelectMode.Edge | UnityEngine.ProBuilder.SelectMode.TextureEdge)) != 0;
        bool face = (mode & (UnityEngine.ProBuilder.SelectMode.Face | UnityEngine.ProBuilder.SelectMode.TextureFace)) != 0;
        if (!edge && !face) return;

        foreach (var go in Selection.gameObjects)
        {
            var mesh = go.GetComponent<UnityEngine.ProBuilder.ProBuilderMesh>();
            if (mesh != null) mesh.ClearSelection();
        }

        e.modifiers = edge ? EventModifiers.Control : EventModifiers.Shift;
        e.clickCount = 2;
    }
}
