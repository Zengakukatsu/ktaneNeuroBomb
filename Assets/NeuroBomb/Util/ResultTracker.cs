using System.Collections.Generic;

public sealed class ResultTracker
{
    private readonly BombComponent component;
    private readonly StrikeEvent onStrike;
    private readonly PassEvent onPass;

    private bool struck;
    private bool solved;

    public ResultTracker(BombComponent component)
    {
        this.component = component;

        onStrike = source => {
            if (source == component) struck = true;
            return true;
        };

        onPass = source => {
            if (source == component) solved = true;
            return true;
        };

        component.OnStrike += onStrike;
        component.OnPass += onPass;
    }

    public string Read()
    {
        component.OnStrike -= onStrike;
        component.OnPass -= onPass;

        if (component.Bomb != null && component.Bomb.HasDetonated){return "Bomb exploded!";}
        if (component.Bomb != null && component.Bomb.IsSolved()){return "Bomb defused!";}
        if (struck) return "Strike!";

        if (solved)
        {
            string message = "Module solved!";
            BombManager manager = UnityEngine.Object.FindObjectOfType<BombManager>();

            if (manager != null)
            {
                List<string> names = new List<string>();

                foreach (ModuleInfo info in manager.modules){
                    if (info.component.IsSolved) continue;
                    if (info.component is NeedyComponent) continue;
                    names.Add(info.name);
                }

                if (names.Count > 0){message += " Unsolved modules remaining: " + string.Join(", ", names.ToArray()) + ". Tell the manual reader this module is solved if you want and maybe focus on another module.";}
            }

            return message;
        }

        return "The module remains unsolved.";
    }
}