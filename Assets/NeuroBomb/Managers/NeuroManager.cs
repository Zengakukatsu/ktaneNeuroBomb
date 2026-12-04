using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Assets.Scripts.Progression;
using Assets.Scripts.Settings;

public class NeuroManager : MonoBehaviour {

    private MenuManager menu_manager;
    private BombManager bomb_manager;

    private void Awake()
    {
        DontDestroyOnLoad(gameObject);
    }

	private void Start () 
	{
        //Skip tutorials and title
        ProgressionManager.Instance.RecordHasWatchedGameOverview();
        ProgressionManager.Instance.RecordHasCompletedControlsTutorial();

		PlayerSettingsManager settings_manager = PlayerSettingsManager.Instance;
		PlayerSettings settings = settings_manager.PlayerSettings;
		settings.SkipTitleScreen = true;

		//Auto Load Mods
		settings.UseModsAlways = ConfigHelper.Get(false, "behavior_flags", "auto_load_mods");
        Debug.Log("[NeuroBomb] auto_load_mods read as: " + settings.UseModsAlways);
		settings_manager.SavePlayerSettings();
	}

    private void OnDestroy()
    {
    }
	
	private void Update ()
	{
        if (Input.GetKeyDown(KeyCode.R)){
            ConfigHelper.Reload();
            Debug.Log("[NeuroBomb] Configuration reloaded.");
        }
	}

    void OnLevelWasLoaded(int scene){
        BuildManagerForScene(scene);
    }

	private void BuildManagerForScene(int scene){
        if(scene == 3){

            //Scene 3 is the office. MenuManager is created.
            Debug.Log("[NeuroBomb] Creating MenuManager.");
            menu_manager = gameObject.AddComponent<MenuManager>();
        }
        if(scene == 4){

            //Scene 4 is the mission. BombManager is created.
            Debug.Log("[NeuroBomb] Creating BombManager.");
            bomb_manager = gameObject.AddComponent<BombManager>();
        }
    }
}
