using System;
using System.Collections.Generic;
using StardewMini.Core.Patterns;

namespace StardewMini.Core.Domain
{
    public sealed class Inventory
    {
        private readonly Dictionary<string, int> _items =
            new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

        public IReadOnlyDictionary<string, int> Items => _items;

        public int GetCount(string itemId)
        {
            if (string.IsNullOrWhiteSpace(itemId)) return 0;
            return _items.TryGetValue(itemId, out int count) ? count : 0;
        }

        public void AddItem(string itemId, int quantity)
        {
            if (string.IsNullOrWhiteSpace(itemId) || quantity <= 0) return;
            _items[itemId] = GetCount(itemId) + quantity;
        }

        public bool RemoveItem(string itemId, int quantity)
        {
            if (string.IsNullOrWhiteSpace(itemId) || quantity <= 0) return false;
            int current = GetCount(itemId);
            if (current < quantity) return false;

            int remaining = current - quantity;
            if (remaining == 0)
            {
                _items.Remove(itemId);
            }
            else
            {
                _items[itemId] = remaining;
            }

            return true;
        }

        public void Clear() => _items.Clear();
    }

    public sealed class Farmer
    {
        private IToolStrategy _equippedTool;

        public string Name { get; }
        public int MaxStamina { get; private set; }
        public int Stamina { get; private set; }
        public int Gold { get; private set; }
        public GridCoord Position { get; private set; }
        public Inventory Inventory { get; } = new Inventory();

        public IToolStrategy EquippedTool
        {
            get => _equippedTool;
            set
            {
                if (ReferenceEquals(_equippedTool, value)) return;
                _equippedTool = value;
                OnEquippedToolChanged?.Invoke(_equippedTool);
            }
        }

        public event Action<int, int> OnStaminaChanged;
        public event Action<int> OnGoldChanged;
        public event Action<IToolStrategy> OnEquippedToolChanged;

        public Farmer(string name, int maxStamina, int startingGold, GridCoord startPosition)
        {
            Name = string.IsNullOrWhiteSpace(name) ? "Farmer" : name;
            MaxStamina = Math.Max(1, maxStamina);
            Stamina = MaxStamina;
            Gold = Math.Max(0, startingGold);
            Position = startPosition;
        }

        public void MoveTo(GridCoord target, FarmGrid grid)
        {
            if (grid == null) throw new ArgumentNullException(nameof(grid));
            if (!grid.InBounds(target.X, target.Y))
                throw new StardewDomainException($"Target position {target} is outside farm grid.");

            Position = target;
        }

        public void ConsumeStamina(int amount)
        {
            if (amount <= 0) return;
            if (Stamina < amount)
                throw new OutOfStaminaException($"Insufficient stamina: needed {amount}, current {Stamina}.");

            Stamina -= amount;
            OnStaminaChanged?.Invoke(Stamina, MaxStamina);
        }

        public void RestoreStaminaFull()
        {
            Stamina = MaxStamina;
            OnStaminaChanged?.Invoke(Stamina, MaxStamina);
        }

        public void SetStamina(int value)
        {
            Stamina = Math.Clamp(value, 0, MaxStamina);
            OnStaminaChanged?.Invoke(Stamina, MaxStamina);
        }

        public void IncreaseMaxStamina(int amount)
        {
            if (amount <= 0) return;
            MaxStamina += amount;
            Stamina = Math.Min(MaxStamina, Stamina + amount);
            OnStaminaChanged?.Invoke(Stamina, MaxStamina);
        }

        public void AddGold(int amount)
        {
            if (amount <= 0) return;
            Gold += amount;
            OnGoldChanged?.Invoke(Gold);
        }

        public bool SpendGold(int amount)
        {
            if (amount <= 0) return true;
            if (Gold < amount) return false;

            Gold -= amount;
            OnGoldChanged?.Invoke(Gold);
            return true;
        }

        public void EquipTool(IToolStrategy tool)
        {
            EquippedTool = tool;
        }

        public bool UseEquippedTool(FarmGrid grid, string seedId = null, ICropFactory cropFactory = null)
        {
            return UseEquippedTool(grid, Position, seedId, cropFactory);
        }

        public bool UseEquippedTool(
            FarmGrid grid,
            GridCoord targetCoord,
            string seedId = null,
            ICropFactory cropFactory = null)
        {
            if (grid == null) throw new ArgumentNullException(nameof(grid));
            if (EquippedTool == null) return false;

            var context = new ToolExecutionContext(this, grid, targetCoord, seedId, cropFactory);
            return EquippedTool.Execute(context);
        }

        public bool UseEquippedTool(ToolExecutionContext context)
        {
            if (context == null) throw new ArgumentNullException(nameof(context));
            if (!ReferenceEquals(context.Farmer, this))
                throw new ArgumentException("ToolExecutionContext.Farmer must match this farmer.", nameof(context));
            if (EquippedTool == null) return false;

            return EquippedTool.Execute(context);
        }

        public void RestoreState(int stamina, int gold, GridCoord position, IDictionary<string, int> items)
        {
            Stamina = Math.Clamp(stamina, 0, MaxStamina);
            Gold = Math.Max(0, gold);
            Position = position;
            Inventory.Clear();

            if (items != null)
            {
                foreach (var pair in items)
                {
                    Inventory.AddItem(pair.Key, pair.Value);
                }
            }

            OnStaminaChanged?.Invoke(Stamina, MaxStamina);
            OnGoldChanged?.Invoke(Gold);
        }
    }
}