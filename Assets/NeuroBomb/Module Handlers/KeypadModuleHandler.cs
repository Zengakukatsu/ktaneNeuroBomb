using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using NeuroSdk.Actions;
using NeuroSdk.Json;
using NeuroSdk.Messages.Outgoing;
using NeuroSdk.Websocket;
using Newtonsoft.Json.Linq;

public class KeypadModuleHandler : BombModuleHandler
{

    private const bool use_text_names = true;

    private static readonly Dictionary<string, string> SymbolNames =
        new Dictionary<string, string>{
            { "\u00A9", "copyright" },
            { "\u2605", "filled star" },
            { "\u2606", "hollow star" },
            { "\u067C", "smiley face" },
            { "\u0496", "I with arms and legs" },
            { "\u03A9", "omega" },
            { "\u046C", "upside down triangle with lines" },
            { "\u047C", "pumpkin" },
            { "\u03D7", "H with a flick" },
            { "\u03EB", "right C" },
            { "\u03EC", "six" },
            { "\u03DE", "lightning bolt" },
            { "\u0466", "Pyramid" },
            { "\u04D5", "A E" },
            { "\u0506", "Hook thing" },
            { "\u04EC", "euro" },
            { "\u0488", "hundred thousands sign" },
            { "\u048A", "N with hat" },
            { "\u046F", "dragon" },
            { "\u00BF", "upside-down question mark" },
            { "\u00B6", "paragraph" },
            { "\u03FE", "C with dot" },
            { "\u03FF", "backwards C with dot" },
            { "\u03A8", "pitchfork" },
            { "\u046A", "triangle with three lines" },
            { "\u04A8", "C Q" },
            { "\u0482", "half a hashtag" },
            { "\u03D8", "balloon" },
            { "\u03B6", "squiggly N" },
            { "\u019B", "lambda" },
            { "\u0463", "B with a line" }
        };

    private readonly KeypadComponent component;

    public KeypadModuleHandler(KeypadComponent component)
	{
        this.component = component;
    }

    public override string GetContext(){
        List<string> solved = new List<string>();
        List<string> unsolved = new List<string>();

        foreach (KeypadButton button in component.buttons){
            if (button.IsStayingDown){solved.Add(GetSymbolName(button));}
            else{unsolved.Add(GetSymbolName(button));}}

        StringBuilder context = new StringBuilder();

        context.AppendLine("Symbols solved: " + (solved.Count == 0 ? "none" : string.Join(", ", solved.ToArray())) + ".");
        context.AppendLine("Symbols unsolved: " + (unsolved.Count == 0 ? "none" : string.Join(", ", unsolved.ToArray())) + ".");
        context.Append("Use press_keys with a symbols array in the order to press.");

        return context.ToString();
    }

    public override void RegisterActions(ActionWindow window, BombManager manager)
    {
        window
            .SetContext(GetContext())
            .AddAction(new ActionPressKeys(manager, component))
		    .SetPersistent()
            .Register();
    }

    public static string GetSymbolName(KeypadButton button)
    {
        string symbol = button.GetValue();

        if (!use_text_names) return symbol;

        string name;

        if (!SymbolNames.TryGetValue(symbol, out name)) name = "unknown symbol";

        return name;
    }

    private class ActionPressKeys : BusyAction<List<Selectable>>
    {
        private readonly KeypadComponent component;
        private readonly Dictionary<string, KeypadButton> buttons;

        public ActionPressKeys(BombManager manager, KeypadComponent component) : base(manager)
        {
            this.component = component;

            buttons = component.buttons.ToDictionary(
                button => KeypadModuleHandler.GetSymbolName(button),
                button => button);
        }

        public override string Name{
            get { return "press_keys"; }}

        protected override string Description{
			get{return ConfigHelper.Get("FALLBACK - Enter a list of 1 to 4 symbols to press in order on the keypad.", "action_descriptions", Name);}}

        protected override JsonSchema Schema{
            get{
                return new JsonSchema{
                    Type = JsonSchemaType.Object,
                    Required = new List<string> { "symbols" },
                    Properties = new Dictionary<string, JsonSchema>{
                        {
                            "symbols",
                            new JsonSchema{
                                Type = JsonSchemaType.Array,
                                MinItems = 1,
                                MaxItems = 4,
                                UniqueItems = true,
                                Items = new JsonSchema{
                                    Type = JsonSchemaType.String,
                                    Enum = buttons.Keys
                                        .Select(x => (object)x)
                                        .ToList()
                                }
                            }
                        }
                    }
                };
            }
        }

        protected override ExecutionResult ValidateAction(ActionJData actionData, out List<Selectable> selectables){
            selectables = null;

            JArray symbols = actionData.Data == null
                ? null
                : actionData.Data["symbols"] as JArray;

            if (symbols == null || symbols.Count < 1 || symbols.Count > 4) return ExecutionResult.Failure("symbols must be an array of 1–4 symbol names.");

            List<Selectable> validated = new List<Selectable>();

            foreach (JToken token in symbols){
                if (token.Type != JTokenType.String) return ExecutionResult.Failure("Every symbol must be a string. No keys were pressed.");

                string symbol = token.ToObject<string>();

                KeypadButton button;
                if (!buttons.TryGetValue(symbol, out button)) return ExecutionResult.Failure("Unknown symbol: " + symbol + ". No keys were pressed.");

                Selectable selectable = button.GetComponent<Selectable>();

                if (selectable == null) return ExecutionResult.Failure(symbol + " is not selectable. No keys were pressed.");

                validated.Add(selectable);
            }

            selectables = validated;

            return ExecutionResult.Success(
                "Pressing the requested symbols in order, stopping at the first incorrect key.");
        }

        protected override void Execute(List<Selectable> selectables)
        {
            manager.StartCoroutine(PressKeys(selectables));
        }

        private IEnumerator PressKeys(List<Selectable> selectables)
        {
            manager.IsBusy = true;

            StringBuilder report = new StringBuilder();

            string outcome = "";
            try{
                foreach (Selectable selectable in selectables){
                    if (manager.mission_ended || manager.bomb.HasDetonated || manager.bomb.IsSolved()){
                        report.AppendLine("Mission ended. Sequence stopped.");
                        break;}

                    if (component.IsSolved){
                        report.AppendLine("Module solved. Sequence stopped.");
                        break;}

                    KeypadButton button = selectable == null
                        ? null
                        : selectable.GetComponent<KeypadButton>();

                    if (button == null){
                        report.AppendLine("The next key is unavailable. Sequence stopped.");
                        break;}

                    string symbol = GetSymbolName(button);

                    if (button.IsStayingDown){
                        report.AppendLine("The " + symbol + " key was already pressed.");
                        continue;}

                    ResultTracker result = new ResultTracker(component);

                    try{
                        yield return manager.StartCoroutine(SelectableHelper.SelectInteract(selectable));
                        yield return null;}
                    finally{
                        outcome = result.Read();}

                    if (!button.IsStayingDown){
                        report.AppendLine("The " + symbol + " key was incorrect.");
                        report.AppendLine("Sequence stopped.");
                        break;}

                    report.AppendLine("The " + symbol + " key was pressed correctly.");
                }

                if (!string.IsNullOrEmpty(outcome)){
                    report.AppendLine(outcome);}

                List<string> solved = new List<string>();
                List<string> unsolved = new List<string>();

                foreach (KeypadButton button in component.buttons){
                    if (button.IsStayingDown){
                        solved.Add(GetSymbolName(button));}
                    else{
                        unsolved.Add(GetSymbolName(button));}}

                report.AppendLine("Symbols solved: " + (solved.Count == 0 ? "none" : string.Join(", ", solved.ToArray())) + ".");

                report.AppendLine("Symbols unsolved: " + (unsolved.Count == 0 ? "none" : string.Join(", ", unsolved.ToArray())) + ".");

                Context.Send(report.ToString());
            }
            finally{if (!manager.mission_ended)manager.IsBusy = false;}
        }
    }
}
