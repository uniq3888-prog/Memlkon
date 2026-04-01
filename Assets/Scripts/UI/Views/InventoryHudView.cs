using System;
using System.Collections.Generic;
using MimesisClone.Loot;
using UnityEngine;
using UnityEngine.UIElements;

namespace MimesisClone.UI.Views
{
    public class InventoryHudView
    {
        private readonly VisualElement _root;
        private readonly VisualElement[] _slots = new VisualElement[4];
        private readonly VisualElement[] _slotIcons = new VisualElement[4];
        private readonly Label _hoverName;
        private readonly Label _hoverValue;
        private readonly Label _hoverHint;
        private readonly Label _healthLabel;
        private readonly Label _targetLabel;
        private readonly VisualElement _healthFill;
        private readonly VisualElement _targetPanel;
        private readonly VisualElement _healthPanel;
        private readonly VisualElement _lootHoverPanel;
        private readonly VisualElement _inventoryPanel;
        private readonly VisualElement _damageVignette;
        private readonly VisualElement _deathOverlay;
        private readonly VisualElement _spectatorOverlay;
        private readonly VisualElement _spectatorTargetPanel;
        private readonly Label _spectatorTargetLabel;
        private readonly VisualElement _allDeadOverlay;
        private readonly Label _allDeadCountdown;
        private readonly Button _allDeadExitButton;
        private readonly VisualElement _victoryOverlay;
        private readonly VisualElement _victoryTableBody;
        private readonly Label _victoryCountdown;
        private readonly Button _victoryExitButton;
        private readonly UiAudioSystem _audio;
        private float _damageVignetteIntensity;
        private readonly List<VisualElement> _victoryRows = new(8);

        public InventoryHudView(VisualElement root, UiAudioSystem audio = null)
        {
            _root = root ?? throw new ArgumentNullException(nameof(root));
            _audio = audio;
            _root.pickingMode = PickingMode.Ignore;

            for (int i = 0; i < _slots.Length; i++)
            {
                _slots[i] = _root.Q<VisualElement>($"inventory-slot-{i}");
                _slotIcons[i] = _root.Q<VisualElement>($"inventory-slot-icon-{i}");
                if (_slots[i] != null)
                    _slots[i].pickingMode = PickingMode.Ignore;
            }

            _hoverName = _root.Q<Label>("loot-hover-name");
            _hoverValue = _root.Q<Label>("loot-hover-value");
            _hoverHint = _root.Q<Label>("loot-hover-hint");
            _healthLabel = _root.Q<Label>("health-label");
            _targetLabel = _root.Q<Label>("target-label");
            _healthFill = _root.Q<VisualElement>("health-fill");
            _targetPanel = _root.Q<VisualElement>(className: "target-panel");
            _healthPanel = _root.Q<VisualElement>(className: "health-panel");
            _lootHoverPanel = _root.Q<VisualElement>(className: "loot-hover-panel");
            _inventoryPanel = _root.Q<VisualElement>(className: "inventory-panel");
            _damageVignette = _root.Q<VisualElement>("damage-vignette");
            _deathOverlay = _root.Q<VisualElement>("death-overlay");
            _spectatorOverlay = _root.Q<VisualElement>("spectator-overlay");
            _spectatorTargetPanel = _root.Q<VisualElement>("spectator-target-panel");
            _spectatorTargetLabel = _root.Q<Label>("spectator-target-label");
            _allDeadOverlay = _root.Q<VisualElement>("all-dead-overlay");
            _allDeadCountdown = _root.Q<Label>("all-dead-countdown");
            _allDeadExitButton = _root.Q<Button>("all-dead-exit-button");
            _victoryOverlay = _root.Q<VisualElement>("victory-overlay");
            _victoryTableBody = _root.Q<VisualElement>("victory-table-body");
            _victoryCountdown = _root.Q<Label>("victory-countdown");
            _victoryExitButton = _root.Q<Button>("victory-exit-button");
            if (_damageVignette != null)
            {
                _damageVignette.pickingMode = PickingMode.Ignore;
                _damageVignette.generateVisualContent += OnDamageVignetteGenerateVisualContent;
            }
            SetHover(null);
            SetHealth(100, 100);
            SetTarget(0, 0);
            SetDamageFlash(0f);
            SetAliveMode();
        }

        public void SetSlot(int index, LootItemData itemData, bool isActive)
        {
            if (index < 0 || index >= _slots.Length)
                return;

            var slot = _slots[index];
            var icon = _slotIcons[index];
            if (slot == null || icon == null)
                return;

            slot.EnableInClassList("inventory-slot--active", isActive);

            if (itemData?.HudSprite != null)
            {
                icon.style.backgroundImage = new StyleBackground(itemData.HudSprite);
                icon.style.opacity = 1f;
            }
            else
            {
                icon.style.backgroundImage = StyleKeyword.None;
                icon.style.opacity = 0f;
            }
        }

        public void SetHover(LootItemData itemData)
        {
            if (_hoverName == null || _hoverValue == null || _hoverHint == null)
                return;

            if (itemData == null)
            {
                _hoverName.text = string.Empty;
                _hoverValue.text = string.Empty;
                _hoverHint.text = string.Empty;
                _hoverHint.style.display = DisplayStyle.None;
                return;
            }

            _hoverName.text = itemData.ItemName;
            _hoverValue.text = $"${itemData.Value}";
            _hoverHint.text = "Press E to pick up";
            _hoverHint.style.display = DisplayStyle.Flex;
        }

        public void SetHealth(int current, int max)
        {
            if (_healthLabel != null)
                _healthLabel.text = $"HP {Math.Max(0, current)} / {Math.Max(1, max)}";

            if (_healthFill == null)
                return;

            var normalized = Mathf.Clamp01(max <= 0 ? 0f : (float)current / max);
            _healthFill.style.width = Length.Percent(normalized * 100f);
        }

        public void SetTarget(int deliveredValue, int targetValue)
        {
            if (_targetLabel == null)
                return;

            _targetLabel.text = $"Target: {Mathf.Max(0, deliveredValue)}$ / {Mathf.Max(0, targetValue)}$";
        }

        public void SetDamageFlash(float intensity)
        {
            if (_damageVignette == null)
                return;

            var t = Mathf.Clamp01(intensity);
            if (t <= 0.0001f)
            {
                _damageVignetteIntensity = 0f;
                _damageVignette.style.display = DisplayStyle.None;
                _damageVignette.MarkDirtyRepaint();
                return;
            }

            _damageVignetteIntensity = t;
            _damageVignette.style.display = DisplayStyle.Flex;
            _damageVignette.MarkDirtyRepaint();
        }

        public void SetAliveMode()
        {
            SetHudVisible(true);
            if (_deathOverlay != null)
                _deathOverlay.style.display = DisplayStyle.None;
            if (_spectatorOverlay != null)
                _spectatorOverlay.style.display = DisplayStyle.None;
            if (_spectatorTargetPanel != null)
                _spectatorTargetPanel.style.display = DisplayStyle.None;
            if (_allDeadOverlay != null)
                _allDeadOverlay.style.display = DisplayStyle.None;
            if (_victoryOverlay != null)
                _victoryOverlay.style.display = DisplayStyle.None;
        }

        public void SetSpectatorMode()
        {
            SetHudVisible(false);
            if (_deathOverlay != null)
                _deathOverlay.style.display = DisplayStyle.Flex;
            if (_spectatorOverlay != null)
                _spectatorOverlay.style.display = DisplayStyle.Flex;
            if (_spectatorTargetPanel != null)
                _spectatorTargetPanel.style.display = DisplayStyle.Flex;
            if (_allDeadOverlay != null)
                _allDeadOverlay.style.display = DisplayStyle.None;
            if (_victoryOverlay != null)
                _victoryOverlay.style.display = DisplayStyle.None;
        }

        public void SetAllPlayersDeadMode(int secondsLeft)
        {
            SetHudVisible(false);
            if (_deathOverlay != null)
                _deathOverlay.style.display = DisplayStyle.Flex;
            if (_spectatorOverlay != null)
                _spectatorOverlay.style.display = DisplayStyle.None;
            if (_spectatorTargetPanel != null)
                _spectatorTargetPanel.style.display = DisplayStyle.None;
            if (_allDeadOverlay != null)
                _allDeadOverlay.style.display = DisplayStyle.Flex;
            if (_allDeadCountdown != null)
                _allDeadCountdown.text = $"Returning to main menu in {Mathf.Max(0, secondsLeft)} seconds";
            if (_victoryOverlay != null)
                _victoryOverlay.style.display = DisplayStyle.None;
        }

        public void SetVictoryMode(string stats, int secondsLeft)
        {
            SetHudVisible(false);
            if (_deathOverlay != null)
                _deathOverlay.style.display = DisplayStyle.None;
            if (_spectatorOverlay != null)
                _spectatorOverlay.style.display = DisplayStyle.None;
            if (_spectatorTargetPanel != null)
                _spectatorTargetPanel.style.display = DisplayStyle.None;
            if (_allDeadOverlay != null)
                _allDeadOverlay.style.display = DisplayStyle.None;
            if (_victoryOverlay != null)
                _victoryOverlay.style.display = DisplayStyle.Flex;
            RebuildVictoryTable(stats);
            if (_victoryCountdown != null)
                _victoryCountdown.text = $"Exit to main menu in {Mathf.Max(0, secondsLeft)} seconds...";
        }

        public void BindExitToMenu(Action callback)
        {
            if (_allDeadExitButton == null)
                return;

            _allDeadExitButton.RegisterCallback<PointerEnterEvent>(_ => _audio?.PlayHover());
            _allDeadExitButton.RegisterCallback<ClickEvent>(_ =>
            {
                _audio?.PlayClick();
                callback?.Invoke();
            });

            if (_victoryExitButton == null)
                return;

            _victoryExitButton.RegisterCallback<PointerEnterEvent>(_ => _audio?.PlayHover());
            _victoryExitButton.RegisterCallback<ClickEvent>(_ =>
            {
                _audio?.PlayClick();
                callback?.Invoke();
            });
        }

        public void SetSpectatorTarget(string nickname)
        {
            if (_spectatorTargetLabel == null)
                return;

            _spectatorTargetLabel.text = $"Spectating: {(string.IsNullOrWhiteSpace(nickname) ? "--" : nickname)}";
        }

        public void SetRootVisible(bool visible)
        {
            _root.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
        }

        private void SetHudVisible(bool visible)
        {
            var display = visible ? DisplayStyle.Flex : DisplayStyle.None;
            if (_healthPanel != null)
                _healthPanel.style.display = display;
            if (_lootHoverPanel != null)
                _lootHoverPanel.style.display = display;
            if (_inventoryPanel != null)
                _inventoryPanel.style.display = display;
            if (_targetPanel != null)
                _targetPanel.style.display = display;
            if (visible)
                SetDamageFlash(0f);
        }

        private void RebuildVictoryTable(string statsText)
        {
            if (_victoryTableBody == null)
                return;

            for (int i = 0; i < _victoryRows.Count; i++)
                _victoryRows[i].RemoveFromHierarchy();
            _victoryRows.Clear();

            if (string.IsNullOrWhiteSpace(statsText))
                return;

            var lines = statsText.Split('\n');
            for (int i = 0; i < lines.Length; i++)
            {
                var line = lines[i]?.Trim();
                if (string.IsNullOrEmpty(line) || !line.Contains("|") || line.StartsWith("Player", StringComparison.OrdinalIgnoreCase))
                    continue;

                var columns = line.Split('|');
                if (columns.Length < 5)
                    continue;

                var row = new VisualElement();
                row.AddToClassList("victory-table-row");
                if ((_victoryRows.Count & 1) == 1)
                    row.AddToClassList("victory-table-row--alt");

                AddVictoryCell(row, columns[0], "victory-cell--player", false);
                AddVictoryCell(row, columns[1], "victory-cell--money", false);
                AddVictoryCell(row, columns[2], "victory-cell--items", false);
                AddVictoryCell(row, columns[3], "victory-cell--kills", false);

                var status = columns[4].Trim();
                var isDead = status.Equals("Dead", StringComparison.OrdinalIgnoreCase);
                AddVictoryCell(row, status, "victory-cell--status", isDead);

                _victoryTableBody.Add(row);
                _victoryRows.Add(row);
            }
        }

        private static void AddVictoryCell(VisualElement row, string text, string widthClass, bool isDead)
        {
            var label = new Label(text?.Trim() ?? string.Empty);
            label.AddToClassList("victory-cell");
            label.AddToClassList(widthClass);
            if (isDead)
                label.AddToClassList("victory-status-dead");
            row.Add(label);
        }

        private void OnDamageVignetteGenerateVisualContent(MeshGenerationContext context)
        {
            if (_damageVignetteIntensity <= 0.0001f)
                return;

            var rect = _damageVignette.contentRect;
            if (rect.width <= 1f || rect.height <= 1f)
                return;

            var mesh = context.Allocate(9, 24);
            var x0 = rect.xMin;
            var x1 = rect.xMin + rect.width * 0.5f;
            var x2 = rect.xMax;
            var y0 = rect.yMin;
            var y1 = rect.yMin + rect.height * 0.5f;
            var y2 = rect.yMax;

            var outerColor = new Color(0.85f, 0.07f, 0.07f, Mathf.Lerp(0f, 0.68f, _damageVignetteIntensity));
            var edgeColor = new Color(0.78f, 0.03f, 0.03f, Mathf.Lerp(0f, 0.42f, _damageVignetteIntensity));
            var centerColor = new Color(0.55f, 0.02f, 0.02f, Mathf.Lerp(0f, 0.06f, _damageVignetteIntensity));

            SetVignetteVertex(mesh, 0, x0, y0, outerColor);
            SetVignetteVertex(mesh, 1, x1, y0, edgeColor);
            SetVignetteVertex(mesh, 2, x2, y0, outerColor);
            SetVignetteVertex(mesh, 3, x0, y1, edgeColor);
            SetVignetteVertex(mesh, 4, x1, y1, centerColor);
            SetVignetteVertex(mesh, 5, x2, y1, edgeColor);
            SetVignetteVertex(mesh, 6, x0, y2, outerColor);
            SetVignetteVertex(mesh, 7, x1, y2, edgeColor);
            SetVignetteVertex(mesh, 8, x2, y2, outerColor);

            var index = 0;
            AddVignetteQuad(mesh, ref index, 0, 1, 3, 4);
            AddVignetteQuad(mesh, ref index, 1, 2, 4, 5);
            AddVignetteQuad(mesh, ref index, 3, 4, 6, 7);
            AddVignetteQuad(mesh, ref index, 4, 5, 7, 8);
        }

        private static void SetVignetteVertex(MeshWriteData mesh, int vertexIndex, float x, float y, Color color)
        {
            var vertex = new Vertex
            {
                position = new Vector3(x, y, Vertex.nearZ),
                tint = color,
                uv = Vector2.zero
            };
            mesh.SetNextVertex(vertex);
        }

        private static void AddVignetteQuad(MeshWriteData mesh, ref int index, ushort topLeft, ushort topRight, ushort bottomLeft, ushort bottomRight)
        {
            mesh.SetNextIndex(topLeft);
            mesh.SetNextIndex(topRight);
            mesh.SetNextIndex(bottomLeft);
            mesh.SetNextIndex(topRight);
            mesh.SetNextIndex(bottomRight);
            mesh.SetNextIndex(bottomLeft);
            index += 6;
        }
    }
}
