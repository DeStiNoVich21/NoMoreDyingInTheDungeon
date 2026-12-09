using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.UIElements;

namespace Game.UI
{
    internal sealed class MenuControlsPanel : IDisposable
    {
        private const string Hidden = "hidden";
        private const string CollapsedTitle = "УПРАВЛЕНИЕ  +";
        private const string ExpandedTitle = "УПРАВЛЕНИЕ  −";
        private readonly VisualElement _section;
        private readonly ScrollView _list;
        private readonly Button _toggle;
        private readonly Button _reset;
        private readonly Label _status;
        private readonly InputSystem_Actions _actions = new();
        private readonly InputActionMap _spells = GameplayBindings.CreateSpells();
        private readonly InputAction _rollback = GameplayBindings.CreateRollback();
        private readonly InputAction _counterspell = GameplayBindings.CreateCounterspell();
        private readonly List<BindingRow> _rows = new();
        private InputActionRebindingExtensions.RebindingOperation _capture;

        internal MenuControlsPanel(VisualElement settings)
        {
            _section = settings.Q("controls-section");
            _list = _section.Q<ScrollView>("controls-list");
            _toggle = settings.Q<Button>("settings-controls");
            _reset = _section.Q<Button>("controls-reset");
            _status = _section.Q<Label>("controls-status");

            var player = _actions.Player;
            var actions = new (InputAction Action, string Label)[]
            {
                (player.Move, "Движение"),
                (player.Jump, "Прыжок"),
                (player.Crouch, "Подкат"),
                (player.Attack, "Заговор"),
                (_spells["CastSpell"], "Заклинание"),
                (_counterspell, "Контрзаклинание"),
                (_spells["Select1"], "Заклинание 1"),
                (_spells["Select2"], "Заклинание 2"),
                (_spells["Select3"], "Заклинание 3"),
                (_spells["Select4"], "Заклинание 4"),
                (_rollback, "Откат")
            };

            foreach (var (action, _) in actions)
                GameplayBindings.Load(action);

            AddDeviceRows(actions, "КЛАВИАТУРА И МЫШЬ", false);
            AddDeviceRows(actions, "ГЕЙМПАД", true);
            _toggle.clicked += Toggle;
            _reset.clicked += Reset;
        }

        private void AddDeviceRows((InputAction Action, string Label)[] actions, string heading, bool gamepad)
        {
            var title = new Label(heading);
            title.AddToClassList("controls-heading");
            _list.Add(title);

            foreach (var (action, label) in actions)
            {
                for (int index = 0; index < action.bindings.Count; index++)
                {
                    var binding = action.bindings[index];
                    string path = binding.path;
                    bool buttonPath = gamepad
                        ? action.type == InputActionType.Button && path.StartsWith("<Gamepad>/", StringComparison.Ordinal)
                        : path.StartsWith("<Keyboard>/", StringComparison.Ordinal) || path.StartsWith("<Mouse>/", StringComparison.Ordinal);
                    if (binding.isComposite || !buttonPath) continue;

                    AddRow(action, index, binding.isPartOfComposite ? DirectionLabel(binding.name) : label, gamepad);
                }
            }
        }

        private static string DirectionLabel(string part) => part switch
        {
            "up" => "Движение вперёд",
            "down" => "Движение назад",
            "left" => "Движение влево",
            "right" => "Движение вправо",
            _ => part
        };

        private void AddRow(InputAction action, int index, string label, bool gamepad)
        {
            var button = new Button();
            button.AddToClassList("back-button");
            var row = new BindingRow(action, index, label, gamepad, button);
            button.clicked += () => BeginCapture(row);
            button.RegisterCallback<FocusInEvent>(_ => _list.ScrollTo(button));

            var line = new VisualElement();
            line.AddToClassList("controls-row");
            line.Add(new Label(label));
            line.Add(button);
            _list.Add(line);
            _rows.Add(row);
            row.Refresh();
        }

        private void Toggle()
        {
            if (!_section.ClassListContains(Hidden))
            {
                Close();
                return;
            }

            _status.text = "Выберите кнопку, чтобы изменить назначение.";
            _section.RemoveFromClassList(Hidden);
            _toggle.text = ExpandedTitle;
        }

        internal void Close()
        {
            _capture?.Cancel();
            _section.AddToClassList(Hidden);
            _toggle.text = CollapsedTitle;
        }

        internal bool HandleCancel()
        {
            if (_section.ClassListContains(Hidden)) return false;
            if (_capture != null)
            {
                _capture.Cancel();
                return true;
            }

            Close();
            _toggle.Focus();
            return true;
        }

        private void BeginCapture(BindingRow row)
        {
            _capture?.Cancel();
            _status.text = row.Gamepad
                ? "Нажмите кнопку геймпада. Esc или Start — отмена."
                : "Нажмите клавишу или кнопку мыши. Esc — отмена.";
            row.Button.text = "…";

            var operation = new InputActionRebindingExtensions.RebindingOperation()
                .WithExpectedControlType<ButtonControl>()
                .WithMatchingEventsBeingSuppressed()
                .WithControlsExcluding("<Keyboard>/anyKey")
                .WithControlsExcluding("<Gamepad>/leftStick")
                .WithControlsExcluding("<Gamepad>/rightStick")
                .WithCancelingThrough(row.Gamepad ? "<Gamepad>/start" : "<Keyboard>/escape")
                .WithTimeout(10)
                .OnApplyBinding((capture, path) => Apply(row, capture.selectedControl, path))
                .OnComplete(capture => FinishCapture(row, capture))
                .OnCancel(capture =>
                {
                    _status.text = "Назначение не изменено.";
                    FinishCapture(row, capture);
                });

            if (row.Gamepad)
                operation.WithControlsHavingToMatchPath("<Gamepad>");
            else
                operation.WithControlsHavingToMatchPath("<Keyboard>").WithControlsHavingToMatchPath("<Mouse>");

            _capture = operation;
            operation.Start();
        }

        private void Apply(BindingRow row, InputControl control, string path)
        {
            foreach (var other in _rows)
            {
                if (other == row || !InputControlPath.Matches(other.EffectivePath, control)) continue;
                _status.text = $"Кнопка уже назначена: {other.Label}.";
                return;
            }

            GameplayBindings.Save(row.Action, row.Index, path);
            _status.text = $"{row.Label} — {row.Action.GetBindingDisplayString(row.Index)}.";
        }

        private void FinishCapture(BindingRow row, InputActionRebindingExtensions.RebindingOperation operation)
        {
            _capture = null;
            operation.Dispose();
            row.Refresh();
        }

        private void Reset()
        {
            _capture?.Cancel();
            foreach (var row in _rows)
            {
                GameplayBindings.Reset(row.Action, row.Index);
                row.Refresh();
            }

            PlayerPrefs.Save();
            _status.text = "Восстановлены стандартные назначения.";
        }

        public void Dispose()
        {
            Close();
            _toggle.clicked -= Toggle;
            _reset.clicked -= Reset;
            _list.Clear();
            _actions.Dispose();
            _spells.Dispose();
            _rollback.Dispose();
            _counterspell.Dispose();
        }

        private sealed class BindingRow
        {
            internal readonly InputAction Action;
            internal readonly int Index;
            internal readonly string Label;
            internal readonly bool Gamepad;
            internal readonly Button Button;

            internal BindingRow(InputAction action, int index, string label, bool gamepad, Button button)
            {
                Action = action;
                Index = index;
                Label = label;
                Gamepad = gamepad;
                Button = button;
            }

            internal string EffectivePath => Action.bindings[Index].effectivePath;
            internal void Refresh() => Button.text = Action.GetBindingDisplayString(Index);
        }
    }
}
