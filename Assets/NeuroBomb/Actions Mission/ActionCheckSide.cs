using System;
using System.Collections;
using System.Collections.Generic;
using NeuroSdk.Actions;
using NeuroSdk.Json;
using NeuroSdk.Messages.Outgoing;
using NeuroSdk.Websocket;
using UnityEngine;

public class ActionCheckSides : BusyAction<string> {

	public ActionCheckSides(BombManager bomb_manager) : base(bomb_manager)
	{
	}

	public override string Name {
		get { return "check_sides"; }}
	protected override string Description {
		get { return ConfigHelper.Get("FALLBACK - Look at one side of the bomb and report any batteries, indicators, port plates, or serial number found there. Other sides may contain additional widgets. Remembering what you see will help save time checking.", "action_descriptions", Name);}}
	protected override JsonSchema Schema {
		get {
			return new JsonSchema {
				Type = JsonSchemaType.Object,
				Required = new List<string> { "side" },
				Properties = new Dictionary<string, JsonSchema> {{
						"side",
						new JsonSchema {
							Type = JsonSchemaType.String,
							Enum = new List<object> {
								"top", "left", "right", "bottom", "all"
							}
						}
					}
				}
			};
		}
	}

	protected override ExecutionResult ValidateAction(ActionJData action_data, out string side)
	{
		side = null;

		if (action_data.Data == null || action_data.Data["side"] == null){
			return ExecutionResult.Failure("side was missing.");}

		side = action_data.Data["side"].ToString();

		int side_index = GetSideIndex(side);
		if (side_index < 0 || side_index > 4){
			return ExecutionResult.Failure("That side does not exist.");}

		return ExecutionResult.Success(
			"Checking the " + side + " side(s)...");
	}

	protected override void Execute(string side)
	{
		manager.StartCoroutine(IExecute(side));
	}

	private IEnumerator IExecute(string side)
	{
		manager.IsBusy = true;

		string[] sides = side == "all"
			? new[] { "bottom", "left", "top", "right" }
			: new[] { side };

		List<string> side_reports = new List<string>();

		foreach (string current_side in sides)
		{
			yield return manager.StartCoroutine(
				BombRotationHelper.PeekSide(current_side));

			int side_index = GetSideIndex(current_side);
			List<string> widgets = new List<string>();

			foreach (Widget widget in UnityEngine.Object.FindObjectsOfType<Widget>())
			{
				Quaternion relative_rotation =
					Quaternion.Inverse(manager.bomb.transform.rotation) *
					widget.transform.rotation;

				float y = relative_rotation.eulerAngles.y;
				int widget_side = Mathf.RoundToInt(y / 90f) % 4;

				if (widget_side != side_index)
				{
					continue;
				}

				string info = GetWidgetInfo(widget);

				if (!string.IsNullOrEmpty(info))
				{
					widgets.Add(info);
				}
			}

			string widget_info = widgets.Count == 0
				? "no widgets."
				: string.Join(" ", widgets.ToArray());

			side_reports.Add(
				string.Format("{0}: {1}", current_side, widget_info));
		}

		if (side == "all")
		{
			Context.Send(
				"Results from checking all four sides: " +
				string.Join(" ", side_reports.ToArray()));
		}
		else
		{
			Context.Send(
				"The " + side + " side has: " +
				string.Join(" ", side_reports.ToArray()));
		}

		manager.IsBusy = false;
	}

	private static int GetSideIndex(string side)
	{
		if (side == "bottom") return 0;
		if (side == "left") return 1;
		if (side == "top") return 2;
		if (side == "right") return 3;
		if (side == "all") return 4;
		return -1;
	}

	private static string GetWidgetInfo(Widget widget)
	{
	if (widget is BatteryWidget)
	{
		int count = ((BatteryWidget)widget).GetNumberOfBatteries();

		if (count == 1){
			return "A battery holder containing 1 large battery.";}
		if (count == 2){
			return "A battery holder containing 2 small batteries.";}
		if (count == 0){
			return "An empty battery holder.";}
	}

		if (widget is SerialNumber){
			return "Serial number: " + ((SerialNumber)widget).GetSerialString() + ".";}

		if (widget is IndicatorWidget)
		{
			IndicatorWidget indicator = (IndicatorWidget)widget;

			return "An indicator labeled " +
				indicator.Label + " which is " +
				(indicator.On ? "lit." : "unlit.");
		}

		if (widget is PortWidget)
		{
			PortWidget port_widget = (PortWidget)widget;
			List<string> ports = new List<string>();

			foreach (PortWidget.PortType port in Enum.GetValues(typeof(PortWidget.PortType))){
				if (port_widget.IsPortPresent(port)){
					ports.Add(port.ToString());}
			}

			if (ports.Count == 0){
				return "An empty port plate.";}

			return "A port plate containing " + string.Join(", ", ports.ToArray()) + ".";
		}
		return null;
	}
}
