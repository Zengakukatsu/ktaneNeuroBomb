using System.Collections;
using UnityEngine;

public static class SelectableHelper {

	// Interacts with a Selectable through SelectableManager to
	// set it as the games focused Selectable.
	public static IEnumerator SelectFocus(Selectable selectable)
	{
		selectable.HandleSelect(true);
		yield return new WaitForSeconds(ConfigHelper.Get(0.25f, "timing", "highlight_duration_seconds"));

		KTInputManager.Instance.SelectableManager.Select(selectable, false);
		KTInputManager.Instance.SelectableManager.HandleInteract();

		selectable.HandleDeselect(null);
	}

	// Interacts with a Selectable through it's HandleInteract()
	// without changing the games focused Selectable.
	public static IEnumerator SelectInteract(Selectable selectable)
	{
		selectable.HandleSelect(true);
		yield return new WaitForSeconds(ConfigHelper.Get(0.25f, "timing", "highlight_duration_seconds"));

		selectable.HandleInteract();

		selectable.HandleDeselect(null);
	}

    public static IEnumerator PickupRotation(FloatingHoldable holdable)
    {
        SelectableManager manager = KTInputManager.Instance.SelectableManager;
        float elapsed = 0f;

        while (holdable != null && manager.GetCurrentFloatingHoldable() == holdable){
            if (!Application.isFocused){
                manager.SetControlsRotation(
                    manager.GetBaseHeldObjectTransform().rotation
                    * Quaternion.Euler(
                        manager.GetHeldObjectTiltEulerAngles()));
            }
			
            if (elapsed >= holdable.PickupTime) break;

            yield return null;
            elapsed += Time.deltaTime;
        }
    }
}
