var menu = UnityEngine.Object.FindAnyObjectByType<Game.UI.MainMenuController>();
var root = menu.Root;
var settings = UnityEngine.UIElements.UQueryExtensions.Q<UnityEngine.UIElements.Button>(root, "settings");
settings.Focus();
if (!settings.ClassListContains("menu-button--selected")) throw new System.Exception("Focused button not selected");
var start = UnityEngine.UIElements.UQueryExtensions.Q<UnityEngine.UIElements.Button>(root, "start");
if (!start.ClassListContains("menu-button--receded")) throw new System.Exception("Other button did not recede");
return "PASS: focus selects Settings, Start recedes";
