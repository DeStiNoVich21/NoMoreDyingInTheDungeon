var menu = UnityEngine.Object.FindAnyObjectByType<Game.UI.MainMenuController>();
var root = menu.Root;
UnityEngine.UIElements.Button Button(string name) => UnityEngine.UIElements.UQueryExtensions.Q<UnityEngine.UIElements.Button>(root, name);
void Submit(UnityEngine.UIElements.Button button) { button.Focus(); using (var evt = UnityEngine.UIElements.NavigationSubmitEvent.GetPooled()) button.SendEvent(evt); }
Submit(Button("settings"));
if (UnityEngine.UIElements.UQueryExtensions.Q(root,"settings-panel").ClassListContains("hidden")) throw new System.Exception("Settings submit failed");
Submit(Button("settings-back"));
if (!UnityEngine.UIElements.UQueryExtensions.Q(root,"settings-panel").ClassListContains("hidden")) throw new System.Exception("Settings back failed");
Submit(Button("credits"));
if (UnityEngine.UIElements.UQueryExtensions.Q(root,"credits-panel").ClassListContains("hidden")) throw new System.Exception("Credits submit failed");
Submit(Button("credits-back"));
if (!UnityEngine.UIElements.UQueryExtensions.Q(root,"credits-panel").ClassListContains("hidden")) throw new System.Exception("Credits back failed");
menu.enabled = false;
menu.enabled = true;
Submit(Button("settings"));
if (UnityEngine.UIElements.UQueryExtensions.Q(root,"settings-panel").ClassListContains("hidden")) throw new System.Exception("Re-enabled menu lost callbacks");
Submit(Button("settings-back"));
return "PASS: navigation submit, Settings/Credits/Back, disable/re-enable bindings";

