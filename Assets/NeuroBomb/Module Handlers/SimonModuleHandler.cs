using System.Collections;
using System.Collections.Generic;
using System.Text;
using Newtonsoft.Json.Linq;
using NeuroSdk.Actions;
using NeuroSdk.Json;
using NeuroSdk.Messages.Outgoing;
using NeuroSdk.Websocket;
using UnityEngine;

public class SimonModuleHandler : BombModuleHandler {

	private static readonly string[] colors = {
		"red",
		"blue",
		"green",
		"yellow"
	};

	private readonly SimonComponent component;

	public float glow_check_time;
	public float pause_time = -1f;
	public bool pressing_sequence;

	public SimonModuleHandler(SimonComponent component)
	{
		this.component = component;
	}

	public override string GetContext()
	{
		return "The module has red, blue, green, and yellow buttons. " +
			"Use press_colors with a colors array in the order to press. " +
			"Repeated colors are allowed.";
	}

	public override void RegisterActions(ActionWindow window, BombManager manager)
	{
		glow_check_time = 0f;
		pause_time = -1f;

		window
			.SetContext(GetContext())
			.AddAction(new ActionPressSimonColor(manager, component, this))
			.SetPersistent()
			.Register();

		manager.StartCoroutine(WatchGlows(manager, window));
	}

	public static string GetColorName(int button_index)
	{
		return colors[button_index];
	}

	private IEnumerator WatchGlows(BombManager manager, ActionWindow window)
	{
		yield return null;

		while (!component.IsSolved && !manager.mission_ended){
			if (manager.focus != component || manager.module_window != window){
				yield break;}

			if (pressing_sequence){
				yield return null;
				continue;}

			if (glow_check_time > 0f){glow_check_time -= Time.deltaTime;}
			if (pause_time > 0f){pause_time -= Time.deltaTime;}

			if (glow_check_time <= 0f){
				for (int i = 0; i < component.buttons.Length; i++){
					Animator animator = component.buttons[i].GetComponent<Animator>();
					AnimatorStateInfo state = animator.GetCurrentAnimatorStateInfo(0);

					if (state.shortNameHash != -1749317743) continue;

					Context.Send("The " + colors[i] + " button flashed.", true);

					glow_check_time = 0.55f;
					pause_time = 1f;
					break;
				}
			}

			if (pause_time <= 0f && pause_time > -1f){
				pause_time = -1f;
				Context.Send("There is a long pause.", true);}

			yield return null;
		}
	}
}

public class ActionPressSimonColor : BusyAction<List<Selectable>> {

	private static readonly Dictionary<string, int> button_indices =
		new Dictionary<string, int>{
			{ "red", 0 },
			{ "blue", 1 },
			{ "green", 2 },
			{ "yellow", 3 }
		};

	private readonly SimonComponent component;
	private readonly SimonModuleHandler handler;

	public ActionPressSimonColor(
		BombManager manager,
		SimonComponent component,
		SimonModuleHandler handler) : base(manager)
	{
		this.component = component;
		this.handler = handler;
	}

	public override string Name{
		get { return "press_colors"; }}

	protected override string Description{
		get { return ConfigHelper.Get(
			"FALLBACK - Press 1–5 colors in order using a colors array. " +
			"Repeated colors are allowed. Stops on a strike, module solve, " +
			"or mission end.",
			"action_descriptions", Name); }}

	protected override JsonSchema Schema{
		get{
			return new JsonSchema{
				Type = JsonSchemaType.Object,
				Required = new List<string> { "colors" },
				Properties = new Dictionary<string, JsonSchema>{
					{
						"colors",
						new JsonSchema{
							Type = JsonSchemaType.Array,
							MinItems = 1,
							MaxItems = 5,
							Items = new JsonSchema{
								Type = JsonSchemaType.String,
								Enum = new List<object>{
									"red", "blue", "green", "yellow"
								}
							}
						}
					}
				}
			};
		}
	}

	protected override ExecutionResult ValidateAction(
		ActionJData action_data,
		out List<Selectable> selectables)
	{
		selectables = null;

		JArray requested = action_data.Data == null
			? null
			: action_data.Data["colors"] as JArray;

		if (requested == null || requested.Count < 1 || requested.Count > 5){
			return ExecutionResult.Failure("colors must be an array of 1–5 color names.");}

		List<Selectable> validated = new List<Selectable>();

		foreach (JToken token in requested){
			if (token.Type != JTokenType.String){
				return ExecutionResult.Failure("Every color must be a string. No buttons were pressed.");}

			string color = token.ToObject<string>();
			int button_index;

			if (!button_indices.TryGetValue(color, out button_index)){return ExecutionResult.Failure("Unknown color: " + color + ". No buttons were pressed.");}

			if (button_index >= component.buttons.Length ||
				component.buttons[button_index] == null){
				return ExecutionResult.Failure("The " + color + " button is unavailable.");}

			Selectable selectable = component.buttons[button_index].GetComponent<Selectable>();

			if (selectable == null){return ExecutionResult.Failure("The " + color + " button is not selectable.");}

			validated.Add(selectable);
		}

		selectables = validated;

		return ExecutionResult.Success("Pressing the colors in order, stopping on a strike.");
	}

	protected override void Execute(List<Selectable> selectables)
	{
		manager.StartCoroutine(PressColors(selectables));
	}

	private IEnumerator PressColors(List<Selectable> selectables)
	{
		manager.IsBusy = true;
		handler.pressing_sequence = true;
		handler.pause_time = -1f;

		StringBuilder report = new StringBuilder();
		int attempted = 0;
		ResultTracker result = null;

		try{
			int initial_strikes = manager.bomb.NumStrikes;
			result = new ResultTracker(component);

			foreach (Selectable selectable in selectables){
				if (manager.mission_ended || manager.bomb.HasDetonated || manager.bomb.IsSolved()){
					report.AppendLine("Mission ended. Sequence stopped.");
					break;}

				if (manager.bomb.NumStrikes != initial_strikes){
					report.AppendLine("A strike occurred. Sequence stopped.");
					break;}

				SimonButton button = selectable == null
					? null
					: selectable.GetComponent<SimonButton>();

				if (button == null){
					report.AppendLine("The next button is unavailable. Sequence stopped.");
					break;}

				string color = SimonModuleHandler.GetColorName(button.ButtonIndex);

				attempted++;

				yield return manager.StartCoroutine(SelectableHelper.SelectInteract(selectable));

				yield return null;

				if (manager.bomb.NumStrikes != initial_strikes){
					report.AppendLine(
						"Pressed " + color + ". A strike occurred; sequence stopped.");
					break;}

				report.AppendLine("Pressed " + color + ".");

				if (component.IsSolved){break;}
			}

			if (attempted < selectables.Count){
				List<string> remaining = new List<string>();

				for (int i = attempted; i < selectables.Count; i++){
					SimonButton button = selectables[i] == null
						? null
						: selectables[i].GetComponent<SimonButton>();

					remaining.Add(button == null
						? "(unavailable button)"
						: SimonModuleHandler.GetColorName(button.ButtonIndex));}

				report.AppendLine(
					"Not pressed: " + string.Join(", ", remaining.ToArray()) + ".");
			}

			report.AppendLine(result.Read());
			result = null;

			Context.Send(report.ToString());
		}
		finally{
			if (result != null){result.Read();}

			handler.pressing_sequence = false;
			handler.glow_check_time = 1.5f;
			handler.pause_time = -1f;

			if (!manager.mission_ended){manager.IsBusy = false;}
		}
	}
}