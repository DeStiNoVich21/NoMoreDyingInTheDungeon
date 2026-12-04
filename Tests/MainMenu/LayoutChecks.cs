var menu = UnityEngine.Object.FindAnyObjectByType<Game.UI.MainMenuController>();
var root = menu.Root;
var report = new System.Collections.Generic.List<string>();
foreach (var name in new[] {"title", "start", "settings", "credits", "quit"}) {
 var e = UnityEngine.UIElements.UQueryExtensions.Q(root, name);
 if (e == null || e.layout.width <= 0 || e.layout.height <= 0) throw new System.Exception("Missing/empty: " + name);
 report.Add(name + ": " + e.worldBound);
}
menu.ShowSettings();
if (UnityEngine.UIElements.UQueryExtensions.Q(root,"settings-panel").ClassListContains("hidden")) throw new System.Exception("Settings did not open");
menu.ClosePanel();
menu.ShowCredits();
if (UnityEngine.UIElements.UQueryExtensions.Q(root,"credits-panel").ClassListContains("hidden")) throw new System.Exception("Credits did not open");
menu.ClosePanel();
return report;

