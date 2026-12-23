using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using StardewMini.Core.Domain;

namespace StardewMini.Core.Patterns
{
    public sealed class ToolExecutionContext
    {
        public Farmer Farmer { get; }
        public FarmGrid Grid { get; }
        public GridCoord TargetCoord { get; }
        public string SeedId { get; }
        public ICropFactory CropFactory { get; }

        public ToolExecutionContext(
            Farmer farmer,
            FarmGrid grid,
            GridCoord targetCoord,
            string seedId = null,
            ICropFactory cropFactory = null)
        {
            Farmer = farmer ?? throw new ArgumentNullException(nameof(farmer));
            Grid = grid ?? throw new ArgumentNullException(nameof(grid));
            TargetCoord = targetCoord;
            SeedId = seedId;
            CropFactory = cropFactory;
        }
    }

    public interface IToolStrategy
    {
        string ToolName { get; }
        int StaminaCost { get; }
        bool CanExecute(ToolExecutionContext context);
        bool Execute(ToolExecutionContext context);
    }

    internal static class ToolStrategyHelper
    {
        public static bool TryGetTile(ToolExecutionContext context, out FarmTile tile)
        {
            if (context == null || !context.Grid.InBounds(context.TargetCoord.X, context.TargetCoord.Y))
            {
                tile = null;
                return false;
            }

            tile = context.Grid.GetTile(context.TargetCoord.X, context.TargetCoord.Y);
            return true;
        }

        public static bool ExecuteOnTile(
            IToolStrategy strategy,
            ToolExecutionContext context,
            Func<FarmTile, bool> predicate,
            Action<FarmTile> action)
        {
            if (context == null) throw new ArgumentNullException(nameof(context));
            if (!TryGetTile(context, out FarmTile tile) || !predicate(tile))
            {
                return false;
            }

            context.Farmer.ConsumeStamina(strategy.StaminaCost);
            action(tile);
            return true;
        }
    }

    public sealed class HoeToolStrategy : IToolStrategy
    {
        public const int DefaultStaminaCost = 2;

        public string ToolName => "Hoe";
        public int StaminaCost { get; }

        public HoeToolStrategy(int staminaCost = DefaultStaminaCost)
        {
            if (staminaCost < 0) throw new ArgumentOutOfRangeException(nameof(staminaCost));
            StaminaCost = staminaCost;
        }

        public bool CanExecute(ToolExecutionContext context)
        {
            return ToolStrategyHelper.TryGetTile(context, out FarmTile tile) && CanTill(tile);
        }

        public bool Execute(ToolExecutionContext context)
        {
            return ToolStrategyHelper.ExecuteOnTile(this, context, CanTill, tile => tile.Till());
        }

        private static bool CanTill(FarmTile tile)
        {
            return tile.SoilState == SoilState.Grass && !tile.HasCrop;
        }
    }

    public sealed class WateringCanStrategy : IToolStrategy
    {
        public const int DefaultStaminaCost = 1;

        public string ToolName => "WateringCan";
        public int StaminaCost { get; }

        public WateringCanStrategy(int staminaCost = DefaultStaminaCost)
        {
            if (staminaCost < 0) throw new ArgumentOutOfRangeException(nameof(staminaCost));
            StaminaCost = staminaCost;
        }

        public bool CanExecute(ToolExecutionContext context)
        {
            return ToolStrategyHelper.TryGetTile(context, out FarmTile tile) && CanWater(tile);
        }

        public bool Execute(ToolExecutionContext context)
        {
            return ToolStrategyHelper.ExecuteOnTile(this, context, CanWater, tile => tile.Water());
        }

        private static bool CanWater(FarmTile tile)
        {
            if (tile.SoilState == SoilState.Tilled) return true;
            return tile.SoilState == SoilState.Watered && tile.HasCrop && !tile.Crop.IsWateredToday;
        }
    }

    public sealed class SeedPlanterStrategy : IToolStrategy
    {
        public const int DefaultStaminaCost = 1;
        private const string SeedSuffix = "_seed";

        private readonly ICropFactory _cropFactory;
        private readonly string _defaultSeedId;

        public string ToolName => "SeedPlanter";
        public int StaminaCost { get; }

        public SeedPlanterStrategy(
            ICropFactory cropFactory = null,
            string defaultSeedId = null,
            int staminaCost = DefaultStaminaCost)
        {
            if (staminaCost < 0) throw new ArgumentOutOfRangeException(nameof(staminaCost));
            _cropFactory = cropFactory;
            _defaultSeedId = defaultSeedId;
            StaminaCost = staminaCost;
        }

        public bool CanExecute(ToolExecutionContext context)
        {
            if (!ToolStrategyHelper.TryGetTile(context, out FarmTile tile)) return false;
            if (tile.SoilState == SoilState.Grass || tile.HasCrop) return false;

            ICropFactory factory = ResolveCropFactory(context);
            if (factory == null) return false;

            string rawId = ResolveSeedId(context);
            if (string.IsNullOrWhiteSpace(rawId)) return false;

            string cropId = NormalizeCropId(rawId);
            if (!factory.HasCrop(cropId)) return false;

            string seedItemId = ToSeedItemId(cropId);
            return context.Farmer.Inventory.GetCount(seedItemId) > 0 ||
                   context.Farmer.Inventory.GetCount(cropId) > 0;
        }

        public bool Execute(ToolExecutionContext context)
        {
            if (context == null) throw new ArgumentNullException(nameof(context));
            if (!CanExecute(context)) return false;

            ICropFactory factory = ResolveCropFactory(context);
            string rawId = ResolveSeedId(context);
            string cropId = NormalizeCropId(rawId);
            string seedItemId = ToSeedItemId(cropId);

            // Validate and build crop before spending stamina or consuming inventory.
            CropBase crop = factory.CreateCrop(cropId);

            bool removedSeed = context.Farmer.Inventory.RemoveItem(seedItemId, 1);
            if (!removedSeed && !context.Farmer.Inventory.RemoveItem(cropId, 1))
            {
                return false;
            }

            context.Farmer.ConsumeStamina(StaminaCost);

            FarmTile tile = context.Grid.GetTile(context.TargetCoord.X, context.TargetCoord.Y);
            tile.Plant(crop);
            return true;
        }

        private ICropFactory ResolveCropFactory(ToolExecutionContext context)
        {
            return context.CropFactory ?? _cropFactory;
        }

        private string ResolveSeedId(ToolExecutionContext context)
        {
            return !string.IsNullOrWhiteSpace(context.SeedId) ? context.SeedId : _defaultSeedId;
        }

        private static string NormalizeCropId(string id)
        {
            if (string.IsNullOrWhiteSpace(id)) return string.Empty;
            return id.EndsWith(SeedSuffix, StringComparison.OrdinalIgnoreCase)
                ? id.Substring(0, id.Length - SeedSuffix.Length)
                : id;
        }

        private static string ToSeedItemId(string cropId)
        {
            if (string.IsNullOrWhiteSpace(cropId)) return string.Empty;
            return cropId.EndsWith(SeedSuffix, StringComparison.OrdinalIgnoreCase)
                ? cropId
                : cropId + SeedSuffix;
        }
    }

    public sealed class ScytheHarvestStrategy : IToolStrategy
    {
        public const int DefaultStaminaCost = 1;

        public string ToolName => "Scythe";
        public int StaminaCost { get; }

        public ScytheHarvestStrategy(int staminaCost = DefaultStaminaCost)
        {
            if (staminaCost < 0) throw new ArgumentOutOfRangeException(nameof(staminaCost));
            StaminaCost = staminaCost;
        }

        public bool CanExecute(ToolExecutionContext context)
        {
            return ToolStrategyHelper.TryGetTile(context, out FarmTile tile) && CanHarvest(tile);
        }

        public bool Execute(ToolExecutionContext context)
        {
            return ToolStrategyHelper.ExecuteOnTile(this, context, CanHarvest, tile =>
            {
                string cropId = tile.Crop?.CropId;
                int harvestedResult = tile.Harvest();

                if (!string.IsNullOrWhiteSpace(cropId) && harvestedResult > 0)
                {
                    context.Farmer.Inventory.AddItem(cropId, 1);
                }
            });
        }

        private static bool CanHarvest(FarmTile tile)
        {
            return tile.HasCrop && tile.Crop.IsMature;
        }
    }
    public interface ICropFactory
    {
        bool HasCrop(string cropId);
        CropSpec GetSpec(string cropId);
        bool TryGetSpec(string cropId, out CropSpec spec);
        IReadOnlyCollection<CropSpec> GetAllSpecs();
        CropBase CreateCrop(string cropId, int currentAgeDays = 0, bool isWateredToday = false);
    }

    public sealed class JsonCropFactory : ICropFactory
    {
        private readonly Dictionary<string, CropSpec> _specs =
            new Dictionary<string, CropSpec>(StringComparer.OrdinalIgnoreCase);

        public JsonCropFactory()
        {
        }

        public JsonCropFactory(string json)
        {
            LoadFromJson(json);
        }

        public JsonCropFactory(IEnumerable<CropSpec> specs)
        {
            if (specs == null) throw new ArgumentNullException(nameof(specs));

            foreach (CropSpec spec in specs)
            {
                RegisterSpecInternal(_specs, spec);
            }
        }

        public static JsonCropFactory FromJson(string json)
        {
            return new JsonCropFactory(json);
        }

        public void LoadFromJson(string json)
        {
            if (string.IsNullOrWhiteSpace(json))
                throw new InvalidCropDataException("Crop JSON data cannot be null or empty.");

            object root = SimpleJsonParser.Parse(json);
            var parsedSpecs = new Dictionary<string, CropSpec>(StringComparer.OrdinalIgnoreCase);

            foreach (CropSpec spec in ExtractCropSpecs(root))
            {
                RegisterSpecInternal(parsedSpecs, spec);
            }

            _specs.Clear();
            foreach (KeyValuePair<string, CropSpec> pair in parsedSpecs)
            {
                _specs[pair.Key] = pair.Value;
            }
        }

        public bool HasCrop(string cropId)
        {
            return !string.IsNullOrWhiteSpace(cropId) && _specs.ContainsKey(cropId);
        }

        public CropSpec GetSpec(string cropId)
        {
            if (!TryGetSpec(cropId, out CropSpec spec))
                throw new InvalidCropDataException($"Unknown crop ID '{cropId}'.");

            return spec;
        }

        public bool TryGetSpec(string cropId, out CropSpec spec)
        {
            if (string.IsNullOrWhiteSpace(cropId))
            {
                spec = null;
                return false;
            }

            return _specs.TryGetValue(cropId, out spec);
        }

        public IReadOnlyCollection<CropSpec> GetAllSpecs()
        {
            return _specs.Values;
        }

        public CropBase CreateCrop(string cropId, int currentAgeDays = 0, bool isWateredToday = false)
        {
            CropSpec spec = GetSpec(cropId);
            return spec.IsRegrowable
                ? (CropBase)new RegrowableCrop(spec, currentAgeDays, isWateredToday)
                : new SingleHarvestCrop(spec, currentAgeDays, isWateredToday);
        }

        private static void RegisterSpecInternal(IDictionary<string, CropSpec> target, CropSpec spec)
        {
            if (spec == null)
                throw new InvalidCropDataException("Crop specification cannot be null.");
            if (string.IsNullOrWhiteSpace(spec.CropId))
                throw new InvalidCropDataException("CropId cannot be empty.");
            if (target.ContainsKey(spec.CropId))
                throw new InvalidCropDataException($"Duplicate cropId '{spec.CropId}'.");

            target[spec.CropId] = spec;
        }

        private static IEnumerable<CropSpec> ExtractCropSpecs(object root)
        {
            if (root is List<object> rootArray)
            {
                for (int i = 0; i < rootArray.Count; i++)
                {
                    if (!(rootArray[i] is Dictionary<string, object> itemObj))
                        throw new InvalidCropDataException($"Crop entry at index {i} must be a JSON object.");

                    yield return ParseCropSpec(itemObj, null);
                }

                yield break;
            }

            if (root is Dictionary<string, object> rootObj)
            {
                if (TryGetContainerArray(rootObj, out List<object> cropsArray))
                {
                    for (int i = 0; i < cropsArray.Count; i++)
                    {
                        if (!(cropsArray[i] is Dictionary<string, object> itemObj))
                            throw new InvalidCropDataException($"Crop entry at index {i} must be a JSON object.");

                        yield return ParseCropSpec(itemObj, null);
                    }

                    yield break;
                }

                foreach (KeyValuePair<string, object> pair in rootObj)
                {
                    if (!(pair.Value is Dictionary<string, object> itemObj))
                        throw new InvalidCropDataException($"Crop entry '{pair.Key}' must be a JSON object.");

                    yield return ParseCropSpec(itemObj, pair.Key);
                }

                yield break;
            }

            throw new InvalidCropDataException("Crop JSON root must be a JSON array or object.");
        }

        private static bool TryGetContainerArray(Dictionary<string, object> rootObj, out List<object> array)
        {
            if (TryGetValueIgnoreCase(rootObj, "crops", out object cropsValue))
            {
                if (!(cropsValue is List<object> cropsList))
                    throw new InvalidCropDataException("Property 'crops' must be a JSON array.");

                array = cropsList;
                return true;
            }

            if (TryGetValueIgnoreCase(rootObj, "items", out object itemsValue))
            {
                if (!(itemsValue is List<object> itemsList))
                    throw new InvalidCropDataException("Property 'items' must be a JSON array.");

                array = itemsList;
                return true;
            }

            array = null;
            return false;
        }

        private static CropSpec ParseCropSpec(Dictionary<string, object> obj, string fallbackCropId)
        {
            string cropId = ReadOptionalString(obj, "cropId") ?? ReadOptionalString(obj, "id") ?? fallbackCropId;
            if (string.IsNullOrWhiteSpace(cropId))
                throw new InvalidCropDataException("Crop entry is missing a valid 'cropId'.");

            string name = ReadRequiredString(obj, "name", cropId);
            int seedCost = ReadRequiredInt(obj, "seedCost", cropId);
            int sellPrice = ReadRequiredInt(obj, "sellPrice", cropId);
            int daysToGrow = ReadRequiredInt(obj, "daysToGrow", cropId);

            if (seedCost < 0)
                throw new InvalidCropDataException($"SeedCost cannot be negative for crop '{cropId}'.");
            if (sellPrice < 0)
                throw new InvalidCropDataException($"SellPrice cannot be negative for crop '{cropId}'.");
            if (daysToGrow <= 0)
                throw new InvalidCropDataException($"DaysToGrow must be positive for crop '{cropId}'.");

            bool hasRegrowDays = TryReadOptionalInt(obj, "regrowDays", cropId, out int regrowDays);
            if (!hasRegrowDays)
            {
                regrowDays = 0;
            }

            bool isRegrowable = TryReadOptionalBool(obj, "isRegrowable", cropId, out bool explicitRegrowable)
                ? explicitRegrowable
                : regrowDays > 0;

            if (isRegrowable && regrowDays <= 0)
                throw new InvalidCropDataException($"Regrowable crop '{cropId}' must have positive 'regrowDays'.");
            if (!isRegrowable && regrowDays < 0)
                throw new InvalidCropDataException($"RegrowDays cannot be negative for crop '{cropId}'.");

            return new CropSpec(cropId, name, seedCost, sellPrice, daysToGrow, regrowDays, isRegrowable);
        }

        private static string ReadRequiredString(Dictionary<string, object> obj, string key, string cropId)
        {
            if (!TryGetValueIgnoreCase(obj, key, out object raw) || !(raw is string value) || string.IsNullOrWhiteSpace(value))
                throw new InvalidCropDataException($"Crop '{cropId}' is missing a valid string '{key}'.");

            return value;
        }

        private static string ReadOptionalString(Dictionary<string, object> obj, string key)
        {
            if (!TryGetValueIgnoreCase(obj, key, out object raw) || raw == null)
                return null;

            if (!(raw is string value))
                throw new InvalidCropDataException($"Property '{key}' must be a string.");

            return value;
        }

        private static int ReadRequiredInt(Dictionary<string, object> obj, string key, string cropId)
        {
            if (!TryGetValueIgnoreCase(obj, key, out object raw))
                throw new InvalidCropDataException($"Crop '{cropId}' is missing required integer '{key}'.");

            return ConvertToInt(raw, key, cropId);
        }

        private static bool TryReadOptionalInt(Dictionary<string, object> obj, string key, string cropId, out int result)
        {
            if (!TryGetValueIgnoreCase(obj, key, out object raw) || raw == null)
            {
                result = 0;
                return false;
            }

            result = ConvertToInt(raw, key, cropId);
            return true;
        }

        private static bool TryReadOptionalBool(Dictionary<string, object> obj, string key, string cropId, out bool result)
        {
            if (!TryGetValueIgnoreCase(obj, key, out object raw) || raw == null)
            {
                result = false;
                return false;
            }

            if (!(raw is bool boolValue))
                throw new InvalidCropDataException($"Property '{key}' for crop '{cropId}' must be a boolean.");

            result = boolValue;
            return true;
        }

        private static int ConvertToInt(object raw, string key, string cropId)
        {
            if (raw is long l && l >= int.MinValue && l <= int.MaxValue)
                return (int)l;
            if (raw is int i)
                return i;
            if (raw is double d && Math.Floor(d) == d && d >= int.MinValue && d <= int.MaxValue)
                return (int)d;

            throw new InvalidCropDataException($"Property '{key}' for crop '{cropId}' must be a valid 32-bit integer.");
        }

        private static bool TryGetValueIgnoreCase(Dictionary<string, object> obj, string key, out object value)
        {
            return obj.TryGetValue(key, out value);
        }

        private sealed class SimpleJsonParser
        {
            private readonly string _text;
            private int _index;

            private SimpleJsonParser(string text)
            {
                _text = text;
            }

            public static object Parse(string json)
            {
                var parser = new SimpleJsonParser(json);
                parser.SkipWhitespace();
                object value = parser.ParseValue();
                parser.SkipWhitespace();

                if (parser._index < parser._text.Length)
                    throw new InvalidCropDataException($"Unexpected trailing character '{parser._text[parser._index]}' at position {parser._index}.");

                return value;
            }

            private object ParseValue()
            {
                SkipWhitespace();
                if (_index >= _text.Length)
                    throw new InvalidCropDataException("Unexpected end of JSON input.");

                char c = _text[_index];
                switch (c)
                {
                    case '{':
                        return ParseObject();
                    case '[':
                        return ParseArray();
                    case '"':
                        return ParseString();
                    case 't':
                    case 'f':
                    case 'n':
                        return ParseLiteral();
                    default:
                        if (c == '-' || (c >= '0' && c <= '9'))
                            return ParseNumber();

                        throw new InvalidCropDataException($"Unexpected token '{c}' at position {_index}.");
                }
            }

            private Dictionary<string, object> ParseObject()
            {
                _index++; // '{'
                SkipWhitespace();

                var dict = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);
                if (TryConsume('}'))
                    return dict;

                while (true)
                {
                    SkipWhitespace();
                    if (_index >= _text.Length || _text[_index] != '"')
                        throw new InvalidCropDataException($"Expected string property name at position {_index}.");

                    string key = ParseString();
                    SkipWhitespace();

                    if (!TryConsume(':'))
                        throw new InvalidCropDataException($"Expected ':' after property '{key}' at position {_index}.");

                    object value = ParseValue();
                    dict[key] = value;

                    SkipWhitespace();
                    if (TryConsume(','))
                        continue;
                    if (TryConsume('}'))
                        return dict;

                    throw new InvalidCropDataException($"Expected ',' or '}}' in JSON object at position {_index}.");
                }
            }

            private List<object> ParseArray()
            {
                _index++; // '['
                SkipWhitespace();

                var list = new List<object>();
                if (TryConsume(']'))
                    return list;

                while (true)
                {
                    list.Add(ParseValue());
                    SkipWhitespace();

                    if (TryConsume(','))
                        continue;
                    if (TryConsume(']'))
                        return list;

                    throw new InvalidCropDataException($"Expected ',' or ']' in JSON array at position {_index}.");
                }
            }

            private string ParseString()
            {
                _index++; // opening '"'
                var sb = new StringBuilder();

                while (_index < _text.Length)
                {
                    char c = _text[_index++];
                    if (c == '"')
                        return sb.ToString();

                    if (c < 0x20)
                        throw new InvalidCropDataException($"Unescaped control character in JSON string at position {_index - 1}.");

                    if (c != '\\')
                    {
                        sb.Append(c);
                        continue;
                    }

                    if (_index >= _text.Length)
                        throw new InvalidCropDataException("Unterminated escape sequence in JSON string.");

                    char escaped = _text[_index++];
                    switch (escaped)
                    {
                        case '"': sb.Append('"'); break;
                        case '\\': sb.Append('\\'); break;
                        case '/': sb.Append('/'); break;
                        case 'b': sb.Append('\b'); break;
                        case 'f': sb.Append('\f'); break;
                        case 'n': sb.Append('\n'); break;
                        case 'r': sb.Append('\r'); break;
                        case 't': sb.Append('\t'); break;
                        case 'u':
                            if (_index + 4 > _text.Length)
                                throw new InvalidCropDataException("Incomplete unicode escape sequence in JSON string.");
                            string hex = _text.Substring(_index, 4);
                            if (!ushort.TryParse(hex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out ushort codeUnit))
                                throw new InvalidCropDataException($"Invalid unicode escape '\\u{hex}' in JSON string.");
                            _index += 4;
                            sb.Append((char)codeUnit);
                            break;
                        default:
                            throw new InvalidCropDataException($"Invalid escape character '\\{escaped}' in JSON string.");
                    }
                }

                throw new InvalidCropDataException("Unterminated JSON string.");
            }

            private object ParseNumber()
            {
                int start = _index;
                if (_text[_index] == '-')
                    _index++;

                if (_index >= _text.Length || !IsDigit(_text[_index]))
                    throw new InvalidCropDataException($"Invalid number at position {start}.");

                if (_text[_index] == '0')
                {
                    _index++;
                }
                else
                {
                    while (_index < _text.Length && IsDigit(_text[_index]))
                        _index++;
                }

                bool isFloatingPoint = false;
                if (_index < _text.Length && _text[_index] == '.')
                {
                    isFloatingPoint = true;
                    _index++;
                    if (_index >= _text.Length || !IsDigit(_text[_index]))
                        throw new InvalidCropDataException($"Invalid fractional number at position {start}.");

                    while (_index < _text.Length && IsDigit(_text[_index]))
                        _index++;
                }

                if (_index < _text.Length && (_text[_index] == 'e' || _text[_index] == 'E'))
                {
                    isFloatingPoint = true;
                    _index++;
                    if (_index < _text.Length && (_text[_index] == '+' || _text[_index] == '-'))
                        _index++;

                    if (_index >= _text.Length || !IsDigit(_text[_index]))
                        throw new InvalidCropDataException($"Invalid exponent in number at position {start}.");

                    while (_index < _text.Length && IsDigit(_text[_index]))
                        _index++;
                }

                string raw = _text.Substring(start, _index - start);
                if (!isFloatingPoint &&
                    long.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out long intValue))
                {
                    return intValue;
                }

                if (double.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out double doubleValue) &&
                    !double.IsNaN(doubleValue) &&
                    !double.IsInfinity(doubleValue))
                {
                    return doubleValue;
                }

                throw new InvalidCropDataException($"Invalid numeric literal '{raw}'.");
            }

            private object ParseLiteral()
            {
                if (MatchKeyword("true")) return true;
                if (MatchKeyword("false")) return false;
                if (MatchKeyword("null")) return null;

                throw new InvalidCropDataException($"Unexpected literal at position {_index}.");
            }

            private bool MatchKeyword(string keyword)
            {
                if (_index + keyword.Length > _text.Length)
                    return false;

                if (string.CompareOrdinal(_text, _index, keyword, 0, keyword.Length) != 0)
                    return false;

                _index += keyword.Length;
                return true;
            }

            private bool TryConsume(char expected)
            {
                if (_index < _text.Length && _text[_index] == expected)
                {
                    _index++;
                    return true;
                }

                return false;
            }

            private void SkipWhitespace()
            {
                while (_index < _text.Length)
                {
                    char c = _text[_index];
                    if (c == ' ' || c == '\t' || c == '\r' || c == '\n')
                    {
                        _index++;
                    }
                    else
                    {
                        break;
                    }
                }
            }

            private static bool IsDigit(char c) => c >= '0' && c <= '9';
        }
    }
}
