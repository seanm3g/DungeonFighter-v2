using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Google.Apis.Sheets.v4;
using Google.Apis.Sheets.v4.Data;
using RPGGame.Combat.Rules;

namespace RPGGame.Data
{
    /// <summary>
    /// Writes the card model (body + rules, 2026-11-24) to its own tab: <c>PUSH_ACTION_MODEL [tab]</c>.
    /// Creates the tab when missing and only ever writes that tab; the ACTIONS tab and every other tab are not touched.
    /// </summary>
    public static class ActionModelSheetPush
    {
        public const string DefaultTab = "ACTIONS (RULES MODEL)";

        private static readonly (string Header, string Field)[] Columns =
        {
            ("ACTION", "action"), ("TIER", "tier"), ("RARITY", "rarity"), ("DPS", "dps"), ("#", "numberOfHits"),
            ("DAMAGE", "damage"), ("SPEED", "speed"), ("BLOCK", "block"), ("COST", "cost"), ("TARGET", "target"),
            ("OPENER", "opener"), ("FINISHER", "finisher"), ("TAGS", "tags"), ("RULES", "rules"),
        };

        public static async Task PushAsync(string? tab, string? actionsJsonPath, string? pushConfigPath, CancellationToken ct = default)
        {
            tab = string.IsNullOrWhiteSpace(tab) ? DefaultTab : tab.Trim();
            if (tab.Equals("ACTIONS", StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("PUSH_ACTION_MODEL writes a new tab; it never writes the ACTIONS tab.");
            pushConfigPath = SheetsPushUtilities.EnsurePushConfigExistsOrThrow(pushConfigPath);
            actionsJsonPath ??= GameConstants.TryGetExistingGameDataFilePath("Actions.json") ?? GameConstants.GetGameDataFilePath("Actions.json");
            var cfg = SheetsPushUtilities.LoadPushConfigWithSheetsIdSync(pushConfigPath);
            cfg.Validate();
            if (tab.Equals(cfg.ActionsSheetTabName.Trim(), StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException($"Tab '{tab}' is the live actions tab; pick a new tab name.");

            var rows = BuildRows(File.ReadAllText(actionsJsonPath));
            var service = await SheetsPushUtilities.CreateAuthorizedSheetsServiceAsync(cfg, pushConfigPath, ct).ConfigureAwait(false);
            bool created = await SheetsPushPreflight.CreateTabIfMissingAsync(service, cfg.SpreadsheetId, tab, ct).ConfigureAwait(false);
            var map = await SheetsPushPreflight.FetchTabTitleToSheetIdOrThrowAsync(service, cfg.SpreadsheetId, ct).ConfigureAwait(false);
            int sheetId = map[tab];
            string sheet = SheetsPushUtilities.EscapeSheetName(tab);

            if (!created)
                await service.Spreadsheets.Values.Clear(new ClearValuesRequest(), cfg.SpreadsheetId, $"{sheet}!A:ZZ").ExecuteAsync(ct).ConfigureAwait(false);
            var update = service.Spreadsheets.Values.Update(new ValueRange { Values = rows }, cfg.SpreadsheetId, $"{sheet}!A1");
            update.ValueInputOption = SpreadsheetsResource.ValuesResource.UpdateRequest.ValueInputOptionEnum.RAW;
            var result = await update.ExecuteAsync(ct).ConfigureAwait(false);

            int cols = rows[0].Count;
            int rulesCol = Array.FindIndex(Columns, c => c.Header == "RULES");
            var format = new BatchUpdateSpreadsheetRequest
            {
                Requests = new List<Request>
                {
                    new() { UpdateSheetProperties = new UpdateSheetPropertiesRequest
                    {
                        Properties = new SheetProperties { SheetId = sheetId, GridProperties = new GridProperties { FrozenRowCount = 1, FrozenColumnCount = 1 } },
                        Fields = "gridProperties.frozenRowCount,gridProperties.frozenColumnCount"
                    } },
                    new() { RepeatCell = new RepeatCellRequest
                    {
                        Range = new GridRange { SheetId = sheetId, StartRowIndex = 0, EndRowIndex = 1, StartColumnIndex = 0, EndColumnIndex = cols },
                        Cell = new CellData { UserEnteredFormat = new CellFormat { TextFormat = new TextFormat { Bold = true } } },
                        Fields = "userEnteredFormat.textFormat.bold"
                    } },
                    new() { RepeatCell = new RepeatCellRequest
                    {
                        Range = new GridRange { SheetId = sheetId, StartRowIndex = 1, StartColumnIndex = rulesCol, EndColumnIndex = rulesCol + 2 },
                        Cell = new CellData { UserEnteredFormat = new CellFormat { WrapStrategy = "WRAP" } },
                        Fields = "userEnteredFormat.wrapStrategy"
                    } },
                    new() { UpdateDimensionProperties = new UpdateDimensionPropertiesRequest
                    {
                        Range = new DimensionRange { SheetId = sheetId, Dimension = "COLUMNS", StartIndex = rulesCol, EndIndex = rulesCol + 2 },
                        Properties = new DimensionProperties { PixelSize = 360 },
                        Fields = "pixelSize"
                    } },
                }
            };
            await service.Spreadsheets.BatchUpdate(format, cfg.SpreadsheetId).ExecuteAsync(ct).ConfigureAwait(false);

            Console.WriteLine($"PUSH_ACTION_MODEL: {(created ? "created" : "rewrote")} tab '{tab}' with {rows.Count - 1} action row(s), {result.UpdatedCells} cell(s).");
            Console.WriteLine(SheetsPushPreflight.BuildTabEditUrl(cfg.SpreadsheetId, sheetId));
        }

        /// <summary>Header + one row per action: body columns, RULES as written, the rules in words, description, and any leftover cadence JSON.</summary>
        internal static List<IList<object>> BuildRows(string actionsJson)
        {
            using var doc = JsonDocument.Parse(actionsJson);
            var header = Columns.Select(c => (object)c.Header).ToList();
            header.Add("RULES (READS AS)");
            header.Add("DESCRIPTION");
            header.Add("LEGACY CADENCE (not yet a rule)");
            var rows = new List<IList<object>> { header };
            foreach (var row in doc.RootElement.EnumerateArray())
            {
                var cells = Columns.Select(c => (object)Str(row, c.Field)).ToList();
                string name = Str(row, "action");
                var rules = ActionRules.ParseWritten(Str(row, "rules"), name);
                cells.Add(string.Join("\n", rules.Select(RuleDescriber.Describe)));
                cells.Add(Str(row, "description"));
                cells.Add(Str(row, "cadenceBundlesJson"));
                rows.Add(cells);
            }
            return rows;
        }

        private static string Str(JsonElement row, string field) =>
            !row.TryGetProperty(field, out var v) ? "" : v.ValueKind switch
            {
                JsonValueKind.String => v.GetString() ?? "",
                JsonValueKind.Null => "",
                _ => v.ToString()
            };
    }
}
