using UnityEngine;
using UnityEngine.InputSystem;

internal static class GameplayBindings
{
    private const string Prefix = "GameplayBindings.v1.";

    internal static InputAction CreateRollback() =>
        new("Rollback", InputActionType.Button, "<Keyboard>/r", interactions: "hold(duration=0.3)");

    internal static InputAction CreateCounterspell() =>
        new("Counterspell", InputActionType.Button, "<Keyboard>/e");

    internal static InputActionMap CreateSpells()
    {
        var map = new InputActionMap("Spells");
        var cast = map.AddAction("CastSpell", InputActionType.Button);
        cast.AddBinding("<Mouse>/rightButton");
        cast.AddBinding("<Gamepad>/rightShoulder");
        for (int slot = 1; slot <= 4; slot++)
            map.AddAction($"Select{slot}", InputActionType.Button, $"<Keyboard>/{slot}");

        map.AddAction("Scroll", InputActionType.Value, "<Mouse>/scroll/y");
        return map;
    }

    internal static void Load(InputAction action)
    {
        for (int index = 0; index < action.bindings.Count; index++)
        {
            string path = PlayerPrefs.GetString(GetKey(action, index), string.Empty);
            if (path.Length > 0)
                action.ApplyBindingOverride(index, path);
        }
    }

    internal static void Save(InputAction action, int index, string path)
    {
        action.ApplyBindingOverride(index, path);
        PlayerPrefs.SetString(GetKey(action, index), path);
        PlayerPrefs.Save();
    }

    internal static void Reset(InputAction action, int index)
    {
        action.RemoveBindingOverride(index);
        PlayerPrefs.DeleteKey(GetKey(action, index));
    }

    private static string GetKey(InputAction action, int index)
    {
        var binding = action.bindings[index];
        return $"{Prefix}{action.actionMap?.name}/{action.name}/{binding.name}/{binding.path}";
    }
}
