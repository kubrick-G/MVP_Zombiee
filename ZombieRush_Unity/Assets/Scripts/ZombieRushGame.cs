using System.Collections.Generic;
using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif

// Self-contained Unity MVP. It uses only built-in primitives and UnityEngine APIs.
[Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
public class ZombieRushGame : MonoBehaviour
{
    private enum Phase { Story, Playing, Encounter, Won, Lost }
    private Phase phase = Phase.Story;
    private readonly string[] storyTitles = { "BEFORE THE FALL", "THE ASSAULT", "THE NEXT NIGHT" };
    private readonly string[] storyCopy = {
        "An argument at home ends with a slammed door. She reaches for the words she has been carrying all day. You walk away before she can say them.",
        "On the street, a robber strikes you. He drags you to a large trash can and drops you inside. The lid shuts. Everything goes black.",
        "You wake the next night in the trash can. The street is dark. The dead are walking, and every call fails. Climb out and find your way home."
    };
    private int storyIndex;
    private float storyElapsed, wakeTimer, encounterElapsed;
    private Camera storyCamera;
    private GameObject storyMan, storyWife, storyRobber, encounterWife;
    private Transform wifeHead;
    private float matchTime = 359f;
    private GameObject playerObject;
    private Vector3 lastSafePlayerPosition;
    private CharacterController controller;
    private Camera playerCamera;
    private float yaw = -90f, pitch;
    private Vector3 planarVelocity;
    private float verticalVelocity;
    private int ammo = 2, bandages = 1, health = 100;
    private float stamina = 100f, noiseRadius, messageUntil;
    private string message = "";
    private string endMessage = "";
    private bool hidden, exitOpen, radioHeard, messageRead;
    private string objectiveText = "Reach your home";
    private bool homeReached;
    private int homeSearchStep;
    private readonly Vector3 homePosition = new Vector3(77.5f, 0f, 38.2f);
    private readonly Vector3 suitcasePosition = new Vector3(74.5f, 0f, 41.5f);
    private readonly Vector3 scarfPosition = new Vector3(80.4f, 0f, 41.5f);
    private readonly Vector3 radioPosition = new Vector3(77.5f, 0f, 43.6f);
    private readonly Vector3 towerPosition = new Vector3(207f, 0f, 4.5f);
    private readonly Vector3 evacPosition = new Vector3(213f, 0f, 4.5f);
    private const string ProvisionalWifeMessage = "I kept wanting to tell you. There are three of us now.";
    private int lastStoryAdvanceFrame = -1;
    private bool visualValidationLogged;
    private bool smokeMode;
    private static int smokeRun;
    private int smokeStep, smokeWaypoint;
    private int smokeEvacWaypoint;
    private int smokeInteriorWaypoint;
    private float smokeDistance, smokeStartTime;
    private bool smokeBoundaryTested;
    private readonly Vector3[] smokeRoute = { new(2.2f, 0f, 3.2f), new(42.5f, 0f, 3.2f), new(42.5f, 0f, 29f), new(77.5f, 0f, 29f), new(77.5f, 0f, 35.2f), new(77.5f, 0f, 38.2f) };
    private readonly Vector3[] smokeEvacRoute = { new(77.5f, 0f, 29f), new(210.5f, 0f, 29f), new(210.5f, 0f, 4.5f), new(207f, 0f, 4.5f) };
    private readonly List<Zombie> zombies = new();
    private readonly List<Pickup> pickups = new();
    private readonly Dictionary<Vector2Int, char> map = new();
    private Texture2D facadeTexture;
    private const int WorldWidth = 220, WorldDepth = 46;
    // Environment review mode: keep zombie AI/assets ready, but place them only
    // after the neighborhood and evacuation route are approved.
    private static readonly bool SpawnGameplayZombies = false;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void StartRuntime() { new GameObject("ZombieRush_Runtime").AddComponent<ZombieRushGame>(); }

    private void Start()
    {
        smokeMode = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-zombie-smoke") >= 0;
        if (smokeMode) Debug.Log("ZR_SMOKE begin run=" + smokeRun);
        RenderSettings.ambientLight = new Color(.13f, .18f, .23f);
        RenderSettings.fog = true;
        RenderSettings.fogColor = new Color(.055f, .08f, .12f);
        RenderSettings.fogDensity = .035f;
        GameObject sunObject = GameObject.Find("Directional Light");
        if (sunObject != null && sunObject.TryGetComponent(out Light sunLight))
        {
            sunLight.intensity = .18f;
            sunLight.color = new Color(.38f, .53f, .72f);
        }
        BuildMap();
        CreatePlayer();
        CreateOpeningVisuals();
        string[] launchArgs = System.Environment.GetCommandLineArgs();
        bool previewLiving = System.Array.IndexOf(launchArgs, "-home-preview") >= 0;
        bool previewKitchen = System.Array.IndexOf(launchArgs, "-home-preview-kitchen") >= 0;
        bool previewFridge = System.Array.IndexOf(launchArgs, "-home-preview-fridge") >= 0;
        bool previewRoof = System.Array.IndexOf(launchArgs, "-home-preview-roof") >= 0;
        bool previewTown = System.Array.IndexOf(launchArgs, "-town-preview") >= 0;
        bool previewGarage = System.Array.IndexOf(launchArgs, "-home-preview-garage") >= 0;
        if (previewLiving || previewKitchen || previewFridge || previewRoof || previewTown || previewGarage)
        {
            // Opt-in visual review of the furnished rooms, without a street traversal.
            BeginPlay();
            wakeTimer = 0f;
            playerObject.transform.position = previewGarage ? new Vector3(83f, .02f, 38.2f) :
                previewTown ? new Vector3(27f, .02f, 4.5f) :
                previewRoof ? new Vector3(69.8f, .02f, 32f) :
                previewFridge ? new Vector3(78.2f, .02f, 41.5f) :
                previewKitchen ? new Vector3(80.15f, .02f, 42.1f) : new Vector3(77.5f, .02f, 39.2f);
            lastSafePlayerPosition = playerObject.transform.position;
            playerCamera.transform.localPosition = new Vector3(0f, 1.62f, 0f);
            yaw = previewGarage ? 90f : previewTown ? 0f : previewRoof ? 48f : previewFridge ? 106f : previewKitchen ? 145f : -90f;
            pitch = previewTown ? -9f : previewRoof ? -12f : 0f;
            playerObject.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            playerCamera.transform.localRotation = Quaternion.Euler(pitch, 0f, 0f);
            homeReached = true;
            objectiveText = previewGarage ? "Review the accessible garage" : previewTown ? "Review the closed town houses" : "Review the furnished home";
            // Room lights are enough for review; the flashlight blows out the white fridge.
            Light previewFlashlight = playerCamera.GetComponent<Light>();
            if (previewFlashlight != null && !previewTown) previewFlashlight.enabled = false;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }
        if (SpawnGameplayZombies) CreateZombies();
        else Debug.Log("Zombie placement is disabled for this environment review build.");
        CreatePickups();
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        ShowMessage("The street is too quiet. Move slowly.", 3f);
    }

    private void BuildMap()
    {
        facadeTexture = CreateFacadeTexture();
        MakeCube("NeighborhoodGround", new Vector3(WorldWidth / 2f, -.08f, WorldDepth / 2f), new Vector3(WorldWidth, .08f, WorldDepth), new Color(.055f, .075f, .075f));
        for (int z = 8; z <= 32; z += 12)
            for (int x = 9; x <= 201; x += 12)
                if (!(z == 32 && (x == 69 || x == 81))) BuildNeighborhoodBuilding(x, z);
        for (int x = 5; x < WorldWidth - 5; x += 6)
        {
            MakeCube("SouthStreetMarking", new Vector3(x, .005f, 41f), new Vector3(2.1f, .012f, .065f), new Color(.48f, .44f, .27f));
            MakeCube("NorthStreetMarking", new Vector3(x, .005f, 4f), new Vector3(2.1f, .012f, .065f), new Color(.48f, .44f, .27f));
        }
        BuildStreetDetails();
        BuildBoundaryBuildings();
        foreach (Vector3 hideSpot in new[] { new Vector3(18.5f, 0f, 4.5f), new Vector3(30.5f, 0f, 17.5f), new Vector3(42.5f, 0f, 29.5f), new Vector3(66.5f, 0f, 41.5f), new Vector3(65.5f, 0f, 28.5f) })
        {
            MakeCube("HideZone", hideSpot + Vector3.up * .025f, new Vector3(.8f, .05f, .8f), new Color(.25f, .5f, .2f));
            map[CellAt(hideSpot)] = 'H';
        }
        MakeCube("EvacuationMarker", evacPosition + Vector3.up * .04f, new Vector3(.8f, .08f, .8f), new Color(.2f, .8f, .35f));
        MakeCube("EvacuationBeacon", evacPosition + Vector3.up * .65f, new Vector3(.1f, 1.3f, .1f), new Color(.2f, .95f, .4f));
        GameObject homeMarker = MakeCube("HomeMarker", new Vector3(77.5f, .04f, 35.2f), new Vector3(.85f, .08f, .85f), new Color(1f, .72f, .12f));
        GameObject homeBeacon = MakeCube("HomeBeacon", new Vector3(77.5f, .65f, 35.2f), new Vector3(.1f, 1.3f, .1f), new Color(1f, .82f, .18f));
        Destroy(homeMarker.GetComponent<Collider>()); Destroy(homeBeacon.GetComponent<Collider>());
        MakeCube("HomeFloor", new Vector3(77.5f, .015f, 40.5f), new Vector3(9f, .04f, 9f), new Color(.25f, .23f, .21f));
        MakeCube("HousePorch", new Vector3(77.5f, .065f, 35.55f), new Vector3(3.2f, .13f, 1f), new Color(.34f, .3f, .26f));
        Color homeSiding = new Color(.78f, .8f, .78f);
        MakeCube("HomeWestWall", new Vector3(73f, 1.4f, 40.5f), new Vector3(.2f, 2.8f, 9f), homeSiding);
        // A 1.4 m opening at z=38.2 connects the living area to the garage.
        MakeCube("HomeEastWallFront", new Vector3(82f, 1.4f, 36.75f), new Vector3(.2f, 2.8f, 1.5f), homeSiding);
        MakeCube("HomeEastWallBack", new Vector3(82f, 1.4f, 41.95f), new Vector3(.2f, 2.8f, 6.1f), homeSiding);
        MakeCube("HomeGarageDoorLintel", new Vector3(82f, 2.45f, 38.2f), new Vector3(.2f, .7f, 1.4f), homeSiding);
        MakeCube("HomeBackWall", new Vector3(77.5f, 1.4f, 45f), new Vector3(9.2f, 2.8f, .2f), homeSiding);
        MakeCube("HomeFrontWallLeft", new Vector3(74.75f, 1.4f, 36f), new Vector3(3.5f, 2.8f, .2f), homeSiding);
        MakeCube("HomeFrontWallRight", new Vector3(80.25f, 1.4f, 36f), new Vector3(3.5f, 2.8f, .2f), homeSiding);
        MakeCube("HomeDoorLintel", new Vector3(77.5f, 2.68f, 36f), new Vector3(2f, .24f, .22f), new Color(.42f, .34f, .28f));
        BuildReferenceHouseExterior();
        // An opaque, flat interior ceiling keeps the pitched roof out of sight indoors.
        DecorCube("HomeInteriorCeiling", new Vector3(77.5f, 2.75f, 40.5f), new Vector3(8.8f, .08f, 8.8f), new Color(.76f, .75f, .71f));
        Color roomWall = new Color(.73f, .72f, .68f);
        // The living/bedroom wall meets the side doorway at one flush corner.
        // The former BedroomWallFront projected into the living room, so remove it.
        MakeCube("LivingBedroomPartition", new Vector3(74.4f, 1.35f, 40.6f), new Vector3(2.6f, 2.7f, .16f), roomWall);
        MakeCube("BedroomWallBack", new Vector3(75.7f, 1.35f, 43.65f), new Vector3(.16f, 2.7f, 2.7f), roomWall);
        MakeCube("KitchenWallFront", new Vector3(79.3f, 1.35f, 40.15f), new Vector3(.16f, 2.7f, .9f), roomWall);
        MakeCube("KitchenWallBack", new Vector3(79.3f, 1.35f, 43.65f), new Vector3(.16f, 2.7f, 2.7f), roomWall);
        MakeCube("LivingRoomSofa", new Vector3(74f, .45f, 38.3f), new Vector3(.75f, .9f, 1.65f), new Color(.27f, .32f, .31f));
        MakeCube("LivingRoomTable", new Vector3(75.35f, .24f, 38.3f), new Vector3(.6f, .48f, .85f), new Color(.31f, .23f, .17f));
        MakeCube("BedroomBed", new Vector3(74.25f, .27f, 43.6f), new Vector3(1.7f, .54f, 2f), new Color(.35f, .31f, .32f));
        MakeCube("KitchenCounter", new Vector3(81.15f, .43f, 43.6f), new Vector3(1.1f, .86f, 2.1f), new Color(.29f, .31f, .28f));
        MakeCube("EmptySuitcase", suitcasePosition + Vector3.up * .18f, new Vector3(.7f, .36f, .45f), new Color(.27f, .2f, .16f));
        MakeCube("WifeScarf", scarfPosition + Vector3.up * .035f, new Vector3(.52f, .07f, .2f), new Color(.52f, .24f, .34f));
        MakeCube("HomeRadioTable", radioPosition + Vector3.up * .35f, new Vector3(.9f, .7f, .55f), new Color(.24f, .2f, .16f));
        MakeCube("HomeRadio", radioPosition + Vector3.up * .8f, new Vector3(.42f, .22f, .3f), new Color(.38f, .4f, .34f));
        GameObject homeLight = new GameObject("HomeInteriorLight"); homeLight.transform.SetParent(transform);
        homeLight.transform.position = new Vector3(77.5f, 2.45f, 40.2f);
        Light interior = homeLight.AddComponent<Light>(); interior.type = LightType.Point; interior.range = 9f; interior.intensity = 2f; interior.color = new Color(1f, .67f, .38f);
        BuildHomeInteriorDetails();
        MakeCube("TowerBase", towerPosition + Vector3.up * .1f, new Vector3(.9f, .2f, .9f), new Color(.23f, .4f, .55f));
        MakeCube("TemporaryNetworkTower", towerPosition + Vector3.up * 2f, new Vector3(.15f, 3.8f, .15f), new Color(.35f, .65f, .85f));
        MakeCube("TowerSignal", towerPosition + Vector3.up * 4.1f, new Vector3(.45f, .25f, .45f), new Color(.25f, .85f, 1f));
        MakeCube("WakeupTrashCan", new Vector3(2.2f, .55f, 2f), new Vector3(.8f, 1.1f, .8f), new Color(.16f, .2f, .21f));
        MakeCube("StreetAsphalt", new Vector3(3.4f, -.015f, 4.5f), new Vector3(4.6f, .025f, 2.1f), new Color(.1f, .12f, .14f));
        for (int i = 0; i < 3; i++)
            MakeCube("BrokenLaneStripe", new Vector3(2.2f + i * 1.15f, .005f, 4.5f), new Vector3(.65f, .015f, .06f), new Color(.55f, .49f, .31f));
        MakeCube("AssaultStreetCurb", new Vector3(3.4f, .075f, 3f), new Vector3(4.6f, .15f, .2f), new Color(.28f, .31f, .32f));
        MakeCube("TrashCanLid", new Vector3(2.8f, .08f, 1.8f), new Vector3(.85f, .08f, .8f), new Color(.22f, .26f, .27f));
        MakeCube("DroppedWallet", new Vector3(3.15f, .025f, 2.8f), new Vector3(.24f, .04f, .16f), new Color(.24f, .12f, .08f));
        MakeCube("StreetLampPost", new Vector3(3.8f, 1.8f, 2f), new Vector3(.1f, 3.6f, .1f), new Color(.2f, .24f, .25f));
        MakeCube("StreetLampArm", new Vector3(3.45f, 3.5f, 2f), new Vector3(.8f, .08f, .08f), new Color(.2f, .24f, .25f));
        GameObject lamp = new GameObject("StreetLampGlow"); lamp.transform.SetParent(transform);
        lamp.transform.position = new Vector3(3.1f, 3.35f, 2f);
        Light lampLight = lamp.AddComponent<Light>(); lampLight.type = LightType.Point;
        lampLight.range = 6f; lampLight.intensity = 2f; lampLight.color = new Color(1f, .72f, .38f);
        MakeCube("AbandonedCar", new Vector3(15.8f, .38f, 41.5f), new Vector3(1.2f, .72f, .68f), new Color(.23f, .3f, .34f));
        MakeCube("StreetBarricade", new Vector3(39.5f, .35f, 41.5f), new Vector3(.7f, .7f, .4f), new Color(.36f, .31f, .24f));
        encounterWife = CreateStoryActor("TransformedWife", evacPosition + new Vector3(.75f, 0f, -.65f), new Color(.33f, .21f, .32f));
        wifeHead = encounterWife.transform.Find("Head");
    }

    private void BuildReferenceHouseExterior()
    {
        // Original low-poly construction from the user's exterior reference. The
        // existing playable rooms and open doorway remain in their tested positions.
        Color siding = new Color(.8f, .82f, .8f);
        Color trim = new Color(.9f, .9f, .85f);
        Color charcoal = new Color(.075f, .085f, .095f);
        Color brick = new Color(.36f, .23f, .19f);
        Color glass = new Color(.055f, .095f, .12f);

        // Foundation and narrow vertical battens give the walls visible depth.
        DecorCube("HomeBrickBaseFrontLeft", new Vector3(74.75f, .17f, 35.82f), new Vector3(3.5f, .34f, .27f), brick);
        DecorCube("HomeBrickBaseFrontRight", new Vector3(80.25f, .17f, 35.82f), new Vector3(3.5f, .34f, .27f), brick);
        DecorCube("HomeBrickBaseWest", new Vector3(72.86f, .17f, 40.5f), new Vector3(.28f, .34f, 9.1f), brick);
        DecorCube("HomeBrickBaseEastFront", new Vector3(82.14f, .17f, 36.75f), new Vector3(.28f, .34f, 1.5f), brick);
        DecorCube("HomeBrickBaseEastBack", new Vector3(82.14f, .17f, 41.95f), new Vector3(.28f, .34f, 6.1f), brick);
        for (float x = 73.2f; x < 82f; x += .48f)
        {
            if (x < 75.58f || x > 79.42f)
                DecorCube("HomeBoardBatten", new Vector3(x, 1.65f, 35.85f), new Vector3(.045f, 2.25f, .035f), trim);
        }
        for (float z = 36.2f; z < 44.8f; z += .55f)
        {
            DecorCube("HomeSideBatten", new Vector3(72.85f, 1.65f, z), new Vector3(.04f, 2.25f, .04f), trim);
            if (z < 37.5f || z > 38.9f)
                DecorCube("HomeSideBatten", new Vector3(82.15f, 1.65f, z), new Vector3(.04f, 2.25f, .04f), trim);
        }

        // The reference's tall black-trim windows and an open but visible front door.
        HouseWindow(74.55f, 35.79f, 1.05f, 1.5f, glass, trim);
        HouseWindow(80.45f, 35.79f, .85f, 1.5f, glass, trim);
        DecorCube("FrontDoorHeader", new Vector3(77.5f, 2.52f, 35.78f), new Vector3(2.03f, .14f, .12f), charcoal);
        DecorCube("FrontDoorLeftJamb", new Vector3(76.48f, 1.25f, 35.78f), new Vector3(.12f, 2.5f, .12f), charcoal);
        DecorCube("FrontDoorRightJamb", new Vector3(78.52f, 1.25f, 35.78f), new Vector3(.12f, 2.5f, .12f), charcoal);
        GameObject openDoor = DecorCube("OpenFrontDoor", new Vector3(78.25f, 1.17f, 36.28f), new Vector3(.9f, 2.34f, .08f), charcoal);
        openDoor.transform.rotation = Quaternion.Euler(0f, 62f, 0f);
        DecorCube("PorchDeck", new Vector3(77.5f, .22f, 35.36f), new Vector3(8.5f, .27f, 1.3f), brick);
        DecorCube("PorchStep", new Vector3(77.5f, .08f, 34.55f), new Vector3(3f, .16f, .72f), brick);
        foreach (float x in new[] { 73.75f, 76.05f, 78.95f, 81.25f })
        {
            MakeCube("PorchColumn", new Vector3(x, 1.67f, 34.93f), new Vector3(.17f, 2.65f, .17f), trim);
            MakeCube("PorchColumnBase", new Vector3(x, .4f, 34.93f), new Vector3(.3f, .37f, .3f), trim);
            DecorCube("PorchCapital", new Vector3(x, 2.98f, 34.93f), new Vector3(.34f, .15f, .34f), trim);
        }

        // Main roof runs across the house; the taller forward-facing gable projects
        // over the porch as in the supplied image.
        RoofPanel("HomeMainRoofFront", new Vector3(77.5f, 3.58f, 38.1f), new Vector3(11f, .18f, 5.15f), -15.5f, true, charcoal);
        RoofPanel("HomeMainRoofBack", new Vector3(77.5f, 3.58f, 42.9f), new Vector3(11f, .18f, 5.15f), 15.5f, true, charcoal);
        DecorCube("HomeMainRoofSoffit", new Vector3(77.5f, 2.86f, 40.5f), new Vector3(11f, .1f, 10.25f), trim);
        // The side walls stop at the ceiling. Fill the triangular attic ends so
        // an oblique exterior view cannot see through the roof into dark space.
        GableSide("HomeMainWestGable", 72.78f, 35.7f, 45.3f, 2.78f, 4.20f, siding, false);
        GableSide("HomeMainEastGable", 82.22f, 35.7f, 45.3f, 2.78f, 4.20f, siding, true);
        // Match the vertical siding below; this also makes the infill read as a
        // wall in the low night lighting instead of a black triangular opening.
        foreach (float z in new[] { 36.5f, 37.3f, 38.1f, 38.9f, 39.7f, 40.5f, 41.3f, 42.1f, 42.9f, 43.7f, 44.5f })
        {
            float top = 4.20f - Mathf.Abs(z - 40.5f) * (1.42f / 4.8f);
            float height = Mathf.Max(.05f, top - 2.83f);
            DecorCube("HomeWestGableBatten", new Vector3(72.74f, 2.78f + height * .5f, z), new Vector3(.05f, height, .045f), trim);
            DecorCube("HomeEastGableBatten", new Vector3(82.26f, 2.78f + height * .5f, z), new Vector3(.05f, height, .045f), trim);
        }
        GableFace("HomeFrontGable", 77.5f, 34.7f, 4.25f, 3.02f, 5.0f, siding);
        RoofPanel("HomeGableLeft", new Vector3(75.35f, 4.02f, 37.1f), new Vector3(4.8f, .2f, 5.2f), 26f, false, charcoal);
        RoofPanel("HomeGableRight", new Vector3(79.65f, 4.02f, 37.1f), new Vector3(4.8f, .2f, 5.2f), -26f, false, charcoal);
        GableFace("HomeRearGableInfill", 77.5f, 39.58f, 4.25f, 3.02f, 5.0f, siding, true);
        // Close the entire underside of the projecting porch gable. A thin
        // fascia at the edge alone left an obvious dark cavity from the street.
        DecorCube("HomePorchRoofSoffit", new Vector3(77.5f, 2.94f, 37.1f), new Vector3(9f, .14f, 5.2f), trim);
        DecorCube("HomeFrontEaveSoffit", new Vector3(77.5f, 2.94f, 34.74f), new Vector3(8.65f, .16f, .35f), trim);
        foreach (float x in new[] { 72.98f, 82.02f })
            DecorCube("HomeGableSideSoffit", new Vector3(x, 2.96f, 37.1f), new Vector3(.2f, .14f, 5.2f), trim);
        HouseWindow(77.5f, 34.64f, .75f, .72f, glass, trim, 3.92f);

        // A narrow enclosed passage replaces the former solid connector block.
        MakeCube("ConnectorFrontWall", new Vector3(83f, 1.35f, 36.1f), new Vector3(2.15f, 2.7f, .16f), siding);
        MakeCube("ConnectorBackWall", new Vector3(83f, 1.35f, 44.9f), new Vector3(2.15f, 2.7f, .16f), siding);
        MakeCube("GaragePassageNorthWall", new Vector3(83f, 1.35f, 37.5f), new Vector3(2.15f, 2.7f, .16f), siding);
        MakeCube("GaragePassageSouthWall", new Vector3(83f, 1.35f, 38.9f), new Vector3(2.15f, 2.7f, .16f), siding);
        MakeCube("GaragePassageFloor", new Vector3(83f, .015f, 38.2f), new Vector3(2.15f, .04f, 1.4f), new Color(.33f, .32f, .29f));
        DecorCube("GaragePassageCeiling", new Vector3(83f, 2.71f, 38.2f), new Vector3(2.15f, .08f, 1.4f), trim);
        DecorCube("ConnectorBrickBase", new Vector3(83f, .18f, 35.99f), new Vector3(2.15f, .36f, .28f), brick);
        HouseWindow(83f, 35.87f, .85f, 1.12f, glass, trim);
        // The garage is a real room. Only its inner west wall has a walkable door.
        Color garageWall = new Color(.55f, .56f, .54f);
        MakeCube("GarageWestWallFront", new Vector3(84f, 1.35f, 36.8f), new Vector3(.16f, 2.7f, 1.4f), garageWall);
        MakeCube("GarageWestWallBack", new Vector3(84f, 1.35f, 41.9f), new Vector3(.16f, 2.7f, 6f), garageWall);
        MakeCube("GarageInnerDoorLintel", new Vector3(84f, 2.4f, 38.2f), new Vector3(.16f, .6f, 1.4f), garageWall);
        MakeCube("GarageEastWall", new Vector3(92.1f, 1.35f, 40.5f), new Vector3(.16f, 2.7f, 8.8f), garageWall);
        MakeCube("GarageBackWall", new Vector3(88f, 1.35f, 44.9f), new Vector3(8.2f, 2.7f, .16f), garageWall);
        MakeCube("GarageFrontWall", new Vector3(88f, 1.35f, 36.1f), new Vector3(8.2f, 2.7f, .16f), garageWall);
        MakeCube("GarageFloor", new Vector3(88f, .015f, 40.5f), new Vector3(8.2f, .04f, 8.8f), new Color(.29f, .3f, .29f));
        DecorCube("GarageInteriorCeiling", new Vector3(88f, 2.75f, 40.5f), new Vector3(8.1f, .08f, 8.7f), new Color(.65f, .65f, .62f));
        BuildGarageEquipment();
        GameObject garageLamp = new GameObject("GarageInteriorLight"); garageLamp.transform.SetParent(transform);
        garageLamp.transform.position = new Vector3(88f, 2.35f, 40.5f);
        Light garageLight = garageLamp.AddComponent<Light>(); garageLight.type = LightType.Point;
        garageLight.range = 9f; garageLight.intensity = 1.35f; garageLight.color = new Color(.9f, .83f, .7f);
        // Street-facing garage door stays visually closed and collision-solid.
        DecorCube("GarageBrickBase", new Vector3(88f, .18f, 35.99f), new Vector3(8.25f, .36f, .28f), brick);
        DecorCube("GarageDoor", new Vector3(88f, 1.42f, 35.91f), new Vector3(6.75f, 2.28f, .08f), charcoal);
        for (int i = 0; i < 5; i++)
        {
            float x = 85.32f + i * 1.34f;
            DecorCube("GarageDoorPanel", new Vector3(x, 1.13f, 35.85f), new Vector3(1.12f, .42f, .035f), new Color(.12f, .13f, .14f));
            DecorCube("GarageWindow", new Vector3(x, 2.17f, 35.84f), new Vector3(1.02f, .3f, .04f), glass);
        }
        for (float x = 84.1f; x < 92f; x += .52f)
            DecorCube("GarageBatten", new Vector3(x, 1.63f, 35.94f), new Vector3(.04f, 2.15f, .035f), trim);
        GableFace("GarageFrontGable", 88f, 35.81f, 4.25f, 2.72f, 4.35f, siding);
        RoofPanel("GarageRoofLeft", new Vector3(85.83f, 3.55f, 40.4f), new Vector3(4.9f, .2f, 9.45f), 21f, false, charcoal);
        RoofPanel("GarageRoofRight", new Vector3(90.17f, 3.55f, 40.4f), new Vector3(4.9f, .2f, 9.45f), -21f, false, charcoal);
        DecorCube("GarageDriveway", new Vector3(88f, .01f, 32.2f), new Vector3(7.2f, .02f, 6.8f), new Color(.31f, .32f, .31f));
    }

    private void BuildGarageEquipment()
    {
        Color steel = new Color(.29f, .34f, .36f);
        Color wood = new Color(.32f, .24f, .17f);
        Color rubber = new Color(.075f, .08f, .08f);
        Color red = new Color(.5f, .12f, .1f);
        // Work surface and pegboard sit against the east wall, away from the door.
        MakeCube("GarageWorkbenchTop", new Vector3(91.25f, .89f, 42.3f), new Vector3(.85f, .11f, 2.15f), wood);
        foreach (float z in new[] { 41.43f, 43.17f })
            foreach (float x in new[] { 90.94f, 91.57f })
                MakeCube("GarageBenchLeg", new Vector3(x, .43f, z), new Vector3(.08f, .86f, .08f), steel);
        DecorCube("GaragePegboard", new Vector3(91.95f, 1.75f, 42.3f), new Vector3(.07f, 1.18f, 2.2f), wood * .77f);
        for (float z = 41.35f; z < 43.35f; z += .22f)
            for (float y = 1.35f; y < 2.25f; y += .22f)
                DecorCube("PegHole", new Vector3(91.89f, y, z), new Vector3(.012f, .025f, .025f), new Color(.1f, .095f, .08f));
        MakeCube("GarageToolbox", new Vector3(91.14f, 1.07f, 41.65f), new Vector3(.48f, .28f, .58f), red);
        DecorCube("ToolboxHandle", new Vector3(91.14f, 1.25f, 41.65f), new Vector3(.1f, .07f, .25f), steel);
        DecorCube("ToolboxLatch", new Vector3(90.88f, 1.11f, 41.65f), new Vector3(.035f, .07f, .09f), steel);

        HomeVisualConfig tools = Resources.Load<HomeVisualConfig>("HomeVisualConfig");
        if (tools != null)
        {
            // Keep hand tools on the bench where they can be seen without
            // obstructing the inner door or the walkable center of the garage.
            PlaceHomeVisual(tools.garageDrill, "GarageDrillModel", new Vector3(91.25f, .95f, 42.14f), .38f, 90f);
            PlaceHomeVisual(tools.garageHammer, "GarageHammerModel", new Vector3(91.22f, .95f, 42.58f), .33f, 40f);
            PlaceHomeVisual(tools.garageWrench, "GarageWrenchModel", new Vector3(91.22f, .95f, 42.92f), .29f, 25f);
            PlaceHomeVisual(tools.garagePliers, "GaragePliersModel", new Vector3(91.54f, .95f, 42.76f), .22f, 15f);
            PlaceHomeVisual(tools.garageSaw, "GarageSawModel", new Vector3(91.16f, .95f, 43.17f), .4f, 60f);
        }

        // Upright shelving and supplies occupy the back corner, not the walkway.
        for (float y = .35f; y <= 1.75f; y += .7f)
            MakeCube("GarageStorageShelf", new Vector3(85.65f, y, 44.3f), new Vector3(2.1f, .09f, .62f), steel);
        foreach (float x in new[] { 84.66f, 86.64f })
            foreach (float z in new[] { 44.03f, 44.57f })
                MakeCube("GarageShelfPost", new Vector3(x, .98f, z), new Vector3(.065f, 1.93f, .065f), steel);
        DecorCube("GarageSupplyBox", new Vector3(85.2f, .68f, 44.3f), new Vector3(.66f, .52f, .48f), new Color(.34f, .3f, .22f));
        DecorCube("GarageSupplyBox", new Vector3(86.12f, .67f, 44.3f), new Vector3(.54f, .5f, .46f), new Color(.29f, .27f, .23f));
        for (int i = 0; i < 3; i++)
        {
            GameObject tire = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            tire.name = "GarageSpareTire"; tire.transform.SetParent(transform);
            tire.transform.position = new Vector3(88.15f, .13f + i * .24f, 44.0f);
            tire.transform.localScale = new Vector3(.86f, .115f, .86f);
            tire.GetComponent<Renderer>().material.color = rubber;
            Destroy(tire.GetComponent<Collider>());
            DecorCube("GarageTireHub", new Vector3(88.15f, .255f + i * .24f, 44.0f), new Vector3(.24f, .012f, .24f), steel);
        }
        // A fire extinguisher and folded ladder finish the corner without
        // obstructing the 1.4 m connector or the open garage floor.
        GameObject extinguisher = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        extinguisher.name = "GarageFireExtinguisher"; extinguisher.transform.SetParent(transform);
        extinguisher.transform.position = new Vector3(85f, .36f, 39.35f);
        extinguisher.transform.localScale = new Vector3(.22f, .3f, .22f);
        extinguisher.GetComponent<Renderer>().material.color = red;
        Destroy(extinguisher.GetComponent<Collider>());
        DecorCube("ExtinguisherHandle", new Vector3(85f, .73f, 39.35f), new Vector3(.23f, .06f, .07f), steel);
        foreach (float x in new[] { 89.48f, 89.98f })
            DecorCube("GarageLadderRail", new Vector3(x, 1.05f, 44.55f), new Vector3(.055f, 1.92f, .06f), steel);
        for (float y = .3f; y < 1.9f; y += .32f)
            DecorCube("GarageLadderRung", new Vector3(89.73f, y, 44.55f), new Vector3(.5f, .045f, .06f), steel);
    }

    private void BuildHomeInteriorDetails()
    {
        Color wood = new Color(.29f, .21f, .16f);
        Color pale = new Color(.7f, .67f, .61f);
        Color fabric = new Color(.23f, .3f, .31f);
        Color dark = new Color(.09f, .12f, .13f);
        // Differing floors and wall trim make the three rooms legible on entry.
        DecorCube("LivingFloorboards", new Vector3(77.5f, .045f, 39.2f), new Vector3(8.8f, .03f, 6.1f), wood);
        DecorCube("BedroomRug", new Vector3(74.4f, .075f, 42.1f), new Vector3(2f, .015f, 2.4f), new Color(.36f, .29f, .31f));
        DecorCube("KitchenFloor", new Vector3(80.6f, .075f, 42.3f), new Vector3(2.4f, .015f, 4.6f), new Color(.43f, .43f, .39f));
        foreach (float x in new[] { 73.22f, 81.78f })
            DecorCube("InteriorSkirting", new Vector3(x, .12f, 40.5f), new Vector3(.1f, .2f, 8.7f), pale);
        foreach (float x in new[] { 75.7f, 79.3f })
        {
            float frontJamb = x < 77f ? 40.68f : 40.5f;
            float doorCenter = (frontJamb + 42.35f) * .5f;
            float doorWidth = 42.35f - frontJamb;
            DecorCube("RoomDoorLintel", new Vector3(x, 2.53f, doorCenter), new Vector3(.16f, .34f, doorWidth), new Color(.73f, .72f, .68f));
            if (x > 77f)
            {
                // The bedroom's wall and doorway are flush; the kitchen keeps its trim.
                DecorCube("RoomDoorHead", new Vector3(x, 2.3f, doorCenter), new Vector3(.2f, .13f, doorWidth), pale);
                DecorCube("RoomDoorJamb", new Vector3(x, 1.18f, frontJamb), new Vector3(.2f, 2.3f, .12f), pale);
                DecorCube("RoomDoorJamb", new Vector3(x, 1.18f, 42.35f), new Vector3(.2f, 2.3f, .12f), pale);
            }
        }

        // Living room: couch, cushions, low table, carpet, and a framed photo.
        DecorCube("LivingRug", new Vector3(75.35f, .085f, 38.3f), new Vector3(3.4f, .025f, 2.35f), new Color(.37f, .34f, .3f));
        DecorCube("SofaBack", new Vector3(73.7f, .83f, 38.3f), new Vector3(.2f, .8f, 1.65f), fabric);
        foreach (float z in new[] { 37.7f, 38.3f, 38.9f })
            DecorCube("SofaCushion", new Vector3(74.05f, .88f, z), new Vector3(.65f, .13f, .53f), new Color(.32f, .39f, .39f));
        DecorCube("CoffeeTableTop", new Vector3(75.35f, .52f, 38.3f), new Vector3(.64f, .09f, .9f), wood);
        foreach (float x in new[] { 75.11f, 75.59f })
            foreach (float z in new[] { 37.96f, 38.64f })
                DecorCube("CoffeeTableLeg", new Vector3(x, .25f, z), new Vector3(.07f, .5f, .07f), wood);
        DecorCube("FamilyPhotoFrame", new Vector3(77f, 1.77f, 44.84f), new Vector3(.9f, .68f, .08f), new Color(.13f, .1f, .08f));
        DecorCube("FamilyPhoto", new Vector3(77f, 1.77f, 44.78f), new Vector3(.73f, .52f, .025f), new Color(.45f, .4f, .35f));

        // Bedroom: a readable bed and side furniture, leaving the suitcase open.
        DecorCube("BedFrame", new Vector3(74.25f, .17f, 43.65f), new Vector3(1.86f, .28f, 2.12f), wood);
        DecorCube("BedBlanket", new Vector3(74.25f, .56f, 44.08f), new Vector3(1.68f, .13f, 1.05f), new Color(.34f, .4f, .4f));
        DecorCube("BedPillow", new Vector3(74.25f, .6f, 42.94f), new Vector3(1.4f, .13f, .43f), pale);
        DecorCube("BedroomNightstand", new Vector3(73.55f, .4f, 42.2f), new Vector3(.62f, .8f, .48f), wood);
        DecorCube("NightstandDrawer", new Vector3(73.55f, .48f, 41.93f), new Vector3(.48f, .24f, .035f), new Color(.36f, .27f, .2f));
        DecorCube("BedroomCurtain", new Vector3(73.15f, 1.55f, 43.6f), new Vector3(.06f, 1.35f, .7f), new Color(.52f, .49f, .43f));

        // Kitchen: recognizable appliances and cabinet doors behind the scarf.
        DecorCube("KitchenWorktop", new Vector3(81.18f, .9f, 43.56f), new Vector3(1.18f, .1f, 2.45f), pale);
        DecorCube("CabinetDoorOne", new Vector3(81.17f, .45f, 42.75f), new Vector3(1.2f, .65f, .05f), wood);
        DecorCube("CabinetDoorTwo", new Vector3(81.17f, .45f, 44.3f), new Vector3(1.2f, .65f, .05f), wood);
        DecorCube("SinkBasin", new Vector3(81.15f, .97f, 42.9f), new Vector3(.68f, .035f, .48f), dark);
        DecorCube("SinkTap", new Vector3(81.15f, 1.12f, 43.12f), new Vector3(.05f, .3f, .05f), new Color(.55f, .58f, .57f));
        DecorCube("Stove", new Vector3(80.5f, .46f, 44.25f), new Vector3(.82f, .92f, .65f), new Color(.24f, .26f, .27f));
        foreach (float x in new[] { 80.3f, 80.7f })
            DecorCube("StoveBurner", new Vector3(x, .94f, 44.25f), new Vector3(.2f, .02f, .2f), dark);
        // Keep this simple collider when the imported mesh hides the fallback renderer.
        MakeCube("KitchenFridge", new Vector3(81.12f, .95f, 40.65f), new Vector3(.78f, 1.9f, .85f), new Color(.64f, .66f, .65f));
        DecorCube("FridgeHandle", new Vector3(80.71f, 1.15f, 40.65f), new Vector3(.035f, .36f, .035f), dark);
        MakeInteriorLamp("BedroomLamp", new Vector3(74.5f, 2.3f, 42.6f), new Color(1f, .66f, .42f));
        MakeInteriorLamp("KitchenLamp", new Vector3(80.5f, 2.3f, 42.4f), new Color(1f, .76f, .53f));
        HomeVisualConfig visuals = Resources.Load<HomeVisualConfig>("HomeVisualConfig");
        if (visuals != null)
        {
            if (PlaceHomeVisual(visuals.sofa, "HomeSofaModel", new Vector3(74f, .02f, 38.3f), 1.65f))
                HideHomeCubes("LivingRoomSofa", "SofaBack", "SofaCushion");
            if (PlaceHomeVisual(visuals.bed, "HomeBedModel", new Vector3(74.25f, .02f, 43.65f), 1.8f, 90f))
                HideHomeCubes("BedroomBed", "BedFrame", "BedBlanket", "BedPillow");
            if (PlaceHomeVisual(visuals.fridge, "HomeFridgeModel", new Vector3(81.12f, .02f, 40.65f), 1.0f, 180f, 1.8f))
            {
                HideHomeCubes("KitchenFridge", "FridgeHandle");
                BuildFridgeFront();
            }
            if (PlaceHomeVisual(visuals.coffeeTable, "HomeCoffeeTableModel", new Vector3(75.35f, .02f, 38.3f), .85f))
                HideHomeCubes("LivingRoomTable", "CoffeeTableTop", "CoffeeTableLeg");
        }
        if (smokeMode) ValidateHomeLayout();
    }

    private void BuildFridgeFront()
    {
        // The imported fridge's pale doors read as a blank side at game distance.
        // Thin inset panels and handles sit just in front of its west-facing doors.
        Color door = new Color(.65f, .69f, .70f);
        Color handle = new Color(.24f, .28f, .30f);
        foreach (float z in new[] { 40.43f, 40.87f })
            DecorCube("FridgeDoorPanel", new Vector3(80.68f, 1.01f, z), new Vector3(.025f, 1.54f, .39f), door);
        foreach (float z in new[] { 40.57f, 40.73f })
            DecorCube("FridgeDoorGrip", new Vector3(80.63f, 1.12f, z), new Vector3(.055f, .54f, .035f), handle);
        DecorCube("FridgeBaseVent", new Vector3(80.65f, .14f, 40.65f), new Vector3(.035f, .07f, .72f), handle);
    }

    private bool PlaceHomeVisual(GameObject prefab, string name, Vector3 position, float footprint, float yawDegrees = 0f, float targetHeight = 0f)
    {
        if (prefab == null) return false;
        GameObject model = Instantiate(prefab, transform);
        model.name = name;
        model.transform.position = position;
        if (name == "HomeFridgeModel")
        {
            // This asset ships with both doors swung open. Close them before sizing.
            Transform fridge = model.transform.Find("fridge");
            if (fridge != null)
            {
                Transform leftDoor = fridge.Find("fridge_leftDoor");
                Transform rightDoor = fridge.Find("fridge_rightDoor");
                if (leftDoor != null) leftDoor.localRotation = Quaternion.identity;
                if (rightDoor != null) rightDoor.localRotation = Quaternion.identity;
            }
        }
        model.transform.rotation = Quaternion.Euler(0f, yawDegrees, 0f);
        Renderer[] renderers = model.GetComponentsInChildren<Renderer>();
        if (renderers.Length == 0) { Destroy(model); return false; }
        Bounds bounds = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++) bounds.Encapsulate(renderers[i].bounds);
        float widest = Mathf.Max(bounds.size.x, bounds.size.z);
        if (widest < .01f) { Destroy(model); return false; }
        model.transform.localScale *= targetHeight > 0f ? targetHeight / bounds.size.y : footprint / widest;
        bounds = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++) bounds.Encapsulate(renderers[i].bounds);
        model.transform.position += new Vector3(position.x - bounds.center.x, position.y - bounds.min.y, position.z - bounds.center.z);
        foreach (Collider collider in model.GetComponentsInChildren<Collider>()) Destroy(collider);
        Debug.Log("Zombie Rush home prop: " + name + " from " + prefab.name + ", size=" + bounds.size);
        return true;
    }

    private void ValidateHomeLayout()
    {
        // Runtime check uses actual rendered bounds, after prefab rotation and scaling.
        CheckHomeProp("HomeSofaModel", 73.2f, 76.5f, 36.2f, 39.9f);
        CheckHomeProp("HomeCoffeeTableModel", 73.2f, 76.5f, 36.2f, 39.9f);
        CheckHomeProp("HomeBedModel", 73.2f, 75.55f, 42.3f, 44.9f);
        CheckHomeProp("HomeFridgeModel", 79.45f, 81.85f, 40.1f, 41.8f);
        if (transform.Find("HomeInteriorCeiling") == null) Debug.LogError("ZR_SMOKE FAIL home ceiling missing");
        Transform partition = transform.Find("LivingBedroomPartition");
        if (partition == null || partition.GetComponent<Collider>() == null)
            Debug.LogError("ZR_SMOKE FAIL living/bedroom partition missing");
        if (transform.Find("GarageFloor") == null || transform.Find("GarageInteriorCeiling") == null ||
            transform.Find("GaragePassageFloor") == null || transform.Find("GarageFrontWall") == null)
            Debug.LogError("ZR_SMOKE FAIL accessible garage shell missing");
        HomeVisualConfig garageVisuals = Resources.Load<HomeVisualConfig>("HomeVisualConfig");
        if (garageVisuals != null && garageVisuals.garageDrill != null &&
            transform.Find("GarageDrillModel") == null)
            Debug.LogError("ZR_SMOKE FAIL garage drill model missing");
        Transform fridgeCollider = transform.Find("KitchenFridge");
        if (fridgeCollider == null || fridgeCollider.GetComponent<Collider>() == null)
            Debug.LogError("ZR_SMOKE FAIL fridge collision missing");
    }

    private void CheckHomeProp(string name, float minX, float maxX, float minZ, float maxZ)
    {
        Transform prop = transform.Find(name);
        if (prop == null) { Debug.LogError("ZR_SMOKE FAIL missing " + name); return; }
        Renderer[] renderers = prop.GetComponentsInChildren<Renderer>();
        if (renderers.Length == 0) { Debug.LogError("ZR_SMOKE FAIL no renderer " + name); return; }
        Bounds bounds = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++) bounds.Encapsulate(renderers[i].bounds);
        bool inRoom = bounds.min.x >= minX && bounds.max.x <= maxX && bounds.min.z >= minZ && bounds.max.z <= maxZ && bounds.min.y >= -.05f && bounds.min.y < .15f;
        if (!inRoom) Debug.LogError("ZR_SMOKE FAIL misplaced " + name + " bounds=" + bounds);
        else Debug.Log("ZR_SMOKE home layout PASS " + name + " bounds=" + bounds);
    }

    private void HideHomeCubes(params string[] names)
    {
        foreach (Transform child in transform)
            foreach (string name in names)
                if (child.name == name && child.TryGetComponent(out Renderer renderer)) renderer.enabled = false;
    }

    private void MakeInteriorLamp(string name, Vector3 position, Color color)
    {
        GameObject lamp = new GameObject(name); lamp.transform.SetParent(transform); lamp.transform.position = position;
        Light light = lamp.AddComponent<Light>(); light.type = LightType.Point; light.range = 5f; light.intensity = 1.1f; light.color = color;
        DecorCube(name + "Shade", position + Vector3.up * .15f, new Vector3(.38f, .13f, .38f), new Color(.76f, .67f, .51f));
    }

    private GameObject DecorCube(string name, Vector3 position, Vector3 size, Color color)
    {
        GameObject cube = MakeCube(name, position, size, color);
        Destroy(cube.GetComponent<Collider>());
        return cube;
    }

    private void HouseWindow(float x, float z, float width, float height, Color glass, Color trim, float centerY = 1.57f)
    {
        DecorCube("DarkHouseWindow", new Vector3(x, centerY, z), new Vector3(width, height, .055f), glass);
        DecorCube("WindowSill", new Vector3(x, centerY - height * .5f, z - .035f), new Vector3(width + .18f, .09f, .14f), trim);
        DecorCube("WindowHead", new Vector3(x, centerY + height * .5f, z - .035f), new Vector3(width + .18f, .09f, .14f), trim);
        foreach (float side in new[] { -1f, 1f })
            DecorCube("WindowTrim", new Vector3(x + side * width * .5f, centerY, z - .035f), new Vector3(.08f, height + .12f, .13f), trim);
        DecorCube("WindowMullion", new Vector3(x, centerY, z - .06f), new Vector3(.055f, height, .04f), trim);
        DecorCube("WindowMullion", new Vector3(x, centerY + height * .16f, z - .06f), new Vector3(width, .045f, .04f), trim);
    }

    private void RoofPanel(string name, Vector3 position, Vector3 size, float angle, bool rotateX, Color color)
    {
        GameObject panel = DecorCube(name, position, size, color);
        panel.transform.rotation = rotateX ? Quaternion.Euler(angle, 0f, 0f) : Quaternion.Euler(0f, 0f, angle);
    }

    private void GableFace(string name, float centerX, float z, float halfWidth, float baseY, float peakY, Color color, bool faceBack = false)
    {
        GameObject face = new GameObject(name);
        face.transform.SetParent(transform);
        Mesh mesh = new Mesh();
        mesh.vertices = new[] {
            new Vector3(centerX - halfWidth, baseY, z),
            new Vector3(centerX + halfWidth, baseY, z),
            new Vector3(centerX, peakY, z)
        };
        mesh.triangles = faceBack ? new[] { 0, 1, 2 } : new[] { 0, 2, 1 };
        mesh.RecalculateNormals();
        face.AddComponent<MeshFilter>().mesh = mesh;
        MeshRenderer renderer = face.AddComponent<MeshRenderer>();
        renderer.material = new Material(Shader.Find("Standard"));
        renderer.material.color = color;
        renderer.material.EnableKeyword("_EMISSION");
        renderer.material.SetColor("_EmissionColor", color * .16f);
    }

    private void GableSide(string name, float x, float frontZ, float backZ, float baseY, float peakY, Color color, bool faceEast)
    {
        GameObject face = new GameObject(name);
        face.transform.SetParent(transform);
        Mesh mesh = new Mesh();
        mesh.vertices = new[] {
            new Vector3(x, baseY, frontZ),
            new Vector3(x, peakY, (frontZ + backZ) * .5f),
            new Vector3(x, baseY, backZ)
        };
        mesh.triangles = faceEast ? new[] { 0, 1, 2 } : new[] { 0, 2, 1 };
        mesh.RecalculateNormals();
        face.AddComponent<MeshFilter>().mesh = mesh;
        MeshRenderer renderer = face.AddComponent<MeshRenderer>();
        renderer.material = new Material(Shader.Find("Standard"));
        renderer.material.color = color;
        renderer.material.EnableKeyword("_EMISSION");
        renderer.material.SetColor("_EmissionColor", color * .16f);
    }

    private void BuildNeighborhoodBuilding(int x, int z)
    {
        // Original closed shells inspired by the user's residential references:
        // bungalows, brick Cape Cods, cottages and porch-front farmhouses.
        // The photo files and their watermarks are never used as game textures.
        int variant = ((x / 12) * 3 + z / 12) % 6;
        float width = new[] { 7.1f, 7.45f, 6.95f, 7.55f, 7.25f, 6.9f }[variant];
        float height = new[] { 2.65f, 3.05f, 2.85f, 3.25f, 2.65f, 2.95f }[variant];
        float setback = new[] { .25f, -.14f, .38f, -.22f, .08f, .42f }[variant];
        float cx = x + 4f + (variant % 2 == 0 ? -.16f : .14f);
        float cz = z + 4f + setback;
        const float depth = 7.1f;
        float front = cz - depth * .5f;
        Color wall = new[] {
            new Color(.7f, .68f, .6f), new Color(.48f, .32f, .26f),
            new Color(.64f, .69f, .68f), new Color(.46f, .29f, .25f),
            new Color(.67f, .72f, .65f), new Color(.72f, .69f, .62f)
        }[variant];
        Color trim = variant == 1 || variant == 3 ? new Color(.77f, .75f, .7f) : new Color(.79f, .81f, .78f);
        Color roof = new[] {
            new Color(.18f, .19f, .19f), new Color(.13f, .15f, .17f),
            new Color(.13f, .16f, .2f), new Color(.17f, .18f, .2f),
            new Color(.2f, .21f, .19f), new Color(.16f, .18f, .2f)
        }[variant];
        // One solid collider closes all sides. Doors and windows are visual only.
        MakeCube("ClosedTownHouse", new Vector3(cx, height * .5f, cz), new Vector3(width, height, depth), wall);
        DecorCube("TownHouseFoundation", new Vector3(cx, .14f, cz), new Vector3(width + .12f, .28f, depth + .1f), wall * .58f);
        float pitch = variant == 2 || variant == 5 ? 25f : variant == 0 || variant == 4 ? 17f : 21f;
        float rise = Mathf.Tan(pitch * Mathf.Deg2Rad) * width * .28f;
        float roofY = height + rise * .5f + .08f;
        RoofPanel("TownRoofLeft", new Vector3(cx - width * .25f, roofY, cz), new Vector3(width * .56f, .16f, depth + .55f), pitch, false, roof);
        RoofPanel("TownRoofRight", new Vector3(cx + width * .25f, roofY, cz), new Vector3(width * .56f, .16f, depth + .55f), -pitch, false, roof);
        GableFace("TownFrontGable", cx, front - .04f, width * .5f, height + .02f, height + rise + .08f, wall);
        GableFace("TownRearGable", cx, cz + depth * .5f + .04f, width * .5f, height + .02f, height + rise + .08f, wall, true);
        DecorCube("TownEave", new Vector3(cx, height + .03f, front - .24f), new Vector3(width + .25f, .12f, .18f), trim);

        if (variant == 2 || variant == 4 || variant == 5)
            for (float bx = cx - width * .5f + .47f; bx < cx + width * .5f - .25f; bx += .68f)
                DecorCube("TownSidingBatten", new Vector3(bx, height * .52f, front - .045f), new Vector3(.04f, height * .86f, .035f), trim);
        if (variant == 1 || variant == 3)
            for (float by = .35f; by < height - .25f; by += .42f)
                DecorCube("TownBrickCourse", new Vector3(cx, by, front - .05f), new Vector3(width, .03f, .035f), wall * .72f);

        bool porch = variant != 2 && variant != 5;
        if (porch)
        {
            float porchWidth = width * (variant == 0 ? .72f : .86f);
            DecorCube("TownPorchDeck", new Vector3(cx, .12f, front - .48f), new Vector3(porchWidth, .24f, .84f), wall * .62f);
            DecorCube("TownPorchCanopy", new Vector3(cx, 2.35f, front - .51f), new Vector3(porchWidth + .16f, .14f, 1.12f), roof);
            for (int side = -1; side <= 1; side += 2)
                MakeCube("TownPorchColumn", new Vector3(cx + side * porchWidth * .43f, 1.26f, front - .92f), new Vector3(.12f, 2.18f, .12f), trim);
        }
        else
            DecorCube("TownDoorCanopy", new Vector3(cx, 2.3f, front - .42f), new Vector3(1.35f, .12f, .85f), roof);

        float doorX = cx + (variant == 4 ? .32f : 0f);
        MakeCube("SealedTownDoor", new Vector3(doorX, 1f, front - .08f), new Vector3(.78f, 2f, .12f), variant == 2 ? new Color(.25f, .2f, .18f) : new Color(.12f, .16f, .18f));
        DecorCube("TownDoorHead", new Vector3(doorX, 2.04f, front - .13f), new Vector3(.94f, .09f, .12f), trim);
        DecorCube("TownDoorKnob", new Vector3(doorX + .27f, 1.05f, front - .16f), new Vector3(.07f, .07f, .04f), new Color(.67f, .55f, .28f));
        DecorCube("TownFrontStep", new Vector3(doorX, .07f, front - .98f), new Vector3(1.25f, .14f, .48f), wall * .63f);

        for (int side = -1; side <= 1; side += 2)
        {
            float wx = cx + side * width * .31f;
            bool lit = (variant + side + x / 12) % 5 == 0;
            TownFrontWindow(wx, 1.48f, front, variant == 0 ? .92f : .8f, 1.08f, trim, lit, variant == 2 || variant == 4 || variant == 5);
            TownSideWindow(cx + side * (width * .5f + .025f), cz + .55f, 1.45f, side, trim, lit);
            TownRearWindow(cx + side * width * .27f, cz + depth * .5f, 1.5f, trim, lit);
        }
        if (variant == 1 || variant == 2 || variant == 3 || variant == 5)
            for (int side = -1; side <= 1; side += 2)
                TownDormer(cx + side * width * .22f, height, front + 1.05f, wall, trim, roof);
        if (variant == 0 || variant == 4)
            for (int side = -1; side <= 1; side += 2)
                DecorCube("TownLowHedge", new Vector3(cx + side * width * .32f, .35f, front - .35f), new Vector3(width * .25f, .55f, .35f), new Color(.14f, .22f, .17f));
        if (variant == 2 || variant == 5)
            DecorCube("TownChimney", new Vector3(cx + width * .24f, height + rise * .7f, cz + 1.2f), new Vector3(.42f, 1.1f, .46f), wall * .62f);
        for (int czCell = z; czCell < z + 8; czCell++)
            for (int cxCell = x; cxCell < x + 8; cxCell++) map[new Vector2Int(cxCell, czCell)] = '1';
    }

    private void TownFrontWindow(float x, float y, float front, float width, float height, Color trim, bool lit, bool shutters)
    {
        Color glass = lit ? new Color(.48f, .34f, .19f) : new Color(.055f, .095f, .12f);
        DecorCube("TownFrontWindow", new Vector3(x, y, front - .09f), new Vector3(width, height, .06f), glass);
        DecorCube("TownWindowHead", new Vector3(x, y + height * .5f, front - .13f), new Vector3(width + .18f, .08f, .1f), trim);
        DecorCube("TownWindowSill", new Vector3(x, y - height * .5f, front - .13f), new Vector3(width + .18f, .1f, .15f), trim);
        DecorCube("TownWindowMullion", new Vector3(x, y, front - .13f), new Vector3(.045f, height, .04f), trim);
        if (!shutters) return;
        Color shutter = new Color(.13f, .17f, .18f);
        for (int side = -1; side <= 1; side += 2)
            DecorCube("TownShutter", new Vector3(x + side * (width * .5f + .17f), y, front - .12f), new Vector3(.22f, height + .1f, .055f), shutter);
    }

    private void TownSideWindow(float x, float z, float y, int outward, Color trim, bool lit)
    {
        Color glass = lit ? new Color(.48f, .34f, .19f) : new Color(.055f, .095f, .12f);
        DecorCube("TownSideGlass", new Vector3(x, y, z), new Vector3(.055f, .98f, .78f), glass);
        DecorCube("TownSideWindowHead", new Vector3(x + outward * .035f, y + .5f, z), new Vector3(.09f, .08f, .94f), trim);
        DecorCube("TownSideWindowSill", new Vector3(x + outward * .035f, y - .5f, z), new Vector3(.1f, .09f, .96f), trim);
        DecorCube("TownSideMullion", new Vector3(x, y, z), new Vector3(.065f, .98f, .04f), trim);
    }

    private void TownRearWindow(float x, float back, float y, Color trim, bool lit)
    {
        Color glass = lit ? new Color(.45f, .31f, .17f) : new Color(.055f, .095f, .12f);
        DecorCube("TownRearGlass", new Vector3(x, y, back + .05f), new Vector3(.78f, 1f, .055f), glass);
        DecorCube("TownRearWindowHead", new Vector3(x, y + .52f, back + .1f), new Vector3(.92f, .08f, .1f), trim);
        DecorCube("TownRearWindowSill", new Vector3(x, y - .52f, back + .1f), new Vector3(.94f, .09f, .12f), trim);
        DecorCube("TownRearMullion", new Vector3(x, y, back + .1f), new Vector3(.045f, 1f, .045f), trim);
    }

    private void TownDormer(float x, float houseHeight, float front, Color wall, Color trim, Color roof)
    {
        float baseY = houseHeight + .63f;
        DecorCube("TownDormerBody", new Vector3(x, baseY + .39f, front + .3f), new Vector3(.82f, .78f, .7f), wall);
        TownFrontWindow(x, baseY + .42f, front - .07f, .42f, .48f, trim, false, false);
        RoofPanel("TownDormerRoofLeft", new Vector3(x - .23f, baseY + .87f, front + .3f), new Vector3(.58f, .08f, .85f), 27f, false, roof);
        RoofPanel("TownDormerRoofRight", new Vector3(x + .23f, baseY + .87f, front + .3f), new Vector3(.58f, .08f, .85f), -27f, false, roof);
        GableFace("TownDormerGable", x, front - .07f, .43f, baseY + .77f, baseY + 1.05f, wall);
    }

    private void BuildStreetDetails()
    {
        // The north lane ends at a wreck; follow the cross street and middle lane to home.
        MakeCube("CollapsedRoadBarrier", new Vector3(60f, .6f, 4f), new Vector3(.8f, 1.2f, 7.4f), new Color(.48f, .28f, .13f));
        MakeCube("BarrierWarningStripe", new Vector3(59.5f, .86f, 4f), new Vector3(.08f, .16f, 6.9f), new Color(.87f, .62f, .23f));
        MakeCube("EvacuationRoadblock", new Vector3(105.5f, .42f, 41f), new Vector3(.9f, .84f, 5.2f), new Color(.34f, .32f, .27f));
        foreach (float x in new[] { 18f, 42f, 68f, 95f, 125f, 153f, 181f, 207f })
        {
            float z = x < 80f ? 1.2f : 44.7f;
            MakeCube("StreetlightPole", new Vector3(x, 1.8f, z), new Vector3(.12f, 3.6f, .12f), new Color(.2f, .23f, .24f));
            MakeCube("StreetlightHead", new Vector3(x + .35f, 3.55f, z), new Vector3(.75f, .1f, .22f), new Color(.35f, .32f, .26f));
            GameObject glow = new GameObject("StreetlightGlow"); glow.transform.SetParent(transform); glow.transform.position = new Vector3(x + .55f, 3.35f, z);
            Light light = glow.AddComponent<Light>(); light.type = LightType.Point; light.range = 8f; light.intensity = 1.35f; light.color = new Color(1f, .72f, .43f);
        }
        foreach (Vector3 car in new[] { new Vector3(27f, .42f, 1.3f), new Vector3(54f, .42f, 44.4f), new Vector3(94f, .42f, 1.3f), new Vector3(113f, .42f, 44.4f), new Vector3(155f, .42f, 1.3f), new Vector3(183f, .42f, 44.4f) })
        {
            MakeCube("AbandonedCarBody", car, new Vector3(2.6f, .75f, 1.25f), new Color(.18f + (car.x % 4) * .035f, .23f, .26f));
            MakeCube("BrokenCarGlass", car + Vector3.up * .58f, new Vector3(1.15f, .45f, 1.05f), new Color(.08f, .13f, .17f));
        }
        foreach (Vector3 debris in new[] { new Vector3(33f, .08f, 6.4f), new Vector3(50f, .08f, 29.5f), new Vector3(84f, .08f, 28.7f), new Vector3(111f, .08f, 29.4f), new Vector3(145f, .08f, 28.8f), new Vector3(178f, .08f, 29.2f) })
        {
            MakeCube("ScatteredDebris", debris, new Vector3(.55f, .16f, .24f), new Color(.3f, .25f, .19f)).transform.rotation = Quaternion.Euler(0f, debris.x * 13f, 0f);
        }
        MakeCube("EvacuationGateLeft", new Vector3(209f, 1.2f, 1f), new Vector3(.18f, 2.4f, .18f), new Color(.35f, .45f, .47f));
        MakeCube("EvacuationGateRight", new Vector3(209f, 1.2f, 8f), new Vector3(.18f, 2.4f, .18f), new Color(.35f, .45f, .47f));
        MakeCube("EvacuationGateTop", new Vector3(209f, 2.35f, 4.5f), new Vector3(.18f, .13f, 7f), new Color(.35f, .45f, .47f));
        MakeCube("EvacuationTent", new Vector3(214f, .95f, 12f), new Vector3(4.2f, 1.9f, 4f), new Color(.16f, .25f, .22f));
        MakeCube("EvacuationTruck", new Vector3(213f, .75f, 1.4f), new Vector3(3.6f, 1.5f, 1.8f), new Color(.19f, .27f, .26f));
        MakeCube("BlueEvacLight", new Vector3(209f, 2.7f, 4.5f), new Vector3(.25f, .25f, .25f), new Color(.21f, .75f, 1f));
        GameObject evacLight = new GameObject("EvacuationFloodlight"); evacLight.transform.SetParent(transform); evacLight.transform.position = new Vector3(209f, 3.2f, 4.5f);
        Light flood = evacLight.AddComponent<Light>(); flood.type = LightType.Point; flood.range = 14f; flood.intensity = 2.3f; flood.color = new Color(.32f, .64f, 1f);
        foreach (Vector3 point in new[] { new Vector3(42.5f, 0f, 4f), new Vector3(42.5f, 0f, 29f), new Vector3(77.5f, 0f, 29f), new Vector3(145.5f, 0f, 29f), new Vector3(210.5f, 0f, 29f) })
        {
            GameObject routeMark = MakeCube("ReflectiveRouteMark", point + Vector3.up * .045f, new Vector3(.7f, .09f, .7f), new Color(.65f, .65f, .2f));
            Destroy(routeMark.GetComponent<Collider>());
        }
    }

    private Texture2D CreateFacadeTexture()
    {
        // Original runtime facade artwork for shallow background buildings.
        // No external building pack or protected image is used.
        Texture2D texture = new Texture2D(64, 64, TextureFormat.RGBA32, false);
        Color[] pixels = new Color[64 * 64];
        for (int y = 0; y < 64; y++) for (int x = 0; x < 64; x++)
        {
            bool mortar = y % 8 == 0 || (x + ((y / 8) % 2) * 8) % 16 == 0;
            Color color = mortar ? new Color(.4f, .43f, .45f) : new Color(.67f, .68f, .68f);
            bool window = y > 22 && y < 42 && ((x > 8 && x < 23) || (x > 40 && x < 55));
            if (window) color = new Color(.17f, .28f, .36f);
            if (window && (x == 15 || x == 47 || y == 32)) color = new Color(.38f, .42f, .43f);
            pixels[y * 64 + x] = color;
        }
        texture.SetPixels(pixels); texture.Apply();
        texture.wrapMode = TextureWrapMode.Repeat; texture.filterMode = FilterMode.Bilinear;
        return texture;
    }

    private void BuildBoundaryBuildings()
    {
        // Continuous solid perimeter blocks close every edge. Their front faces
        // are visible buildings, not invisible gameplay walls.
        Color[] walls = {
            new Color(.16f, .19f, .22f), new Color(.24f, .22f, .2f),
            new Color(.19f, .23f, .22f), new Color(.21f, .2f, .24f)
        };
        for (int x = 0; x < WorldWidth; x += 8)
        {
            float span = Mathf.Min(8, WorldWidth - x) + .12f;
            float cx = x + Mathf.Min(8, WorldWidth - x) * .5f;
            float northHeight = 4.2f + (x / 8 % 4) * .65f;
            float southHeight = 4.6f + ((x / 8 + 2) % 4) * .55f;
            Color northWall = new Color(.42f, .43f, .39f) + walls[x / 8 % 4] * .28f;
            Color southWall = new Color(.43f, .41f, .37f) + walls[(x / 8 + 1) % 4] * .28f;
            MakeCube("NorthPerimeterBuilding", new Vector3(cx, northHeight * .5f, -1.2f), new Vector3(span, northHeight, 2.8f), northWall);
            MakeCube("SouthPerimeterBuilding", new Vector3(cx, southHeight * .5f, WorldDepth + 1.2f), new Vector3(span, southHeight, 2.8f), southWall);
            Color roofColor = x / 8 % 3 == 0 ? new Color(.15f, .16f, .17f) : new Color(.21f, .19f, .18f);
            float roofPitch = x / 8 % 2 == 0 ? 22f : 17f;
            for (int side = -1; side <= 1; side += 2)
            {
                RoofPanel("NorthResidentialRoof", new Vector3(cx + side * span * .25f, northHeight + .5f, -1.2f), new Vector3(span * .57f, .13f, 3.3f), -side * roofPitch, false, roofColor);
                RoofPanel("SouthResidentialRoof", new Vector3(cx + side * span * .25f, southHeight + .5f, WorldDepth + 1.2f), new Vector3(span * .57f, .13f, 3.3f), -side * roofPitch, false, roofColor);
            }
            GableFace("NorthResidentialGable", cx, .22f, span * .5f, northHeight, northHeight + 1.05f, northWall, true);
            GableFace("SouthResidentialGable", cx, WorldDepth - .22f, span * .5f, southHeight, southHeight + 1.05f, southWall);
            Color boundaryTrim = new Color(.73f, .73f, .68f);
            DecorCube("NorthEave", new Vector3(cx, northHeight, .24f), new Vector3(span + .08f, .11f, .13f), boundaryTrim);
            DecorCube("SouthEave", new Vector3(cx, southHeight, WorldDepth - .24f), new Vector3(span + .08f, .11f, .13f), boundaryTrim);
            for (int side = -1; side <= 1; side += 2)
            {
                float wx = cx + side * span * .26f;
                TownFrontWindow(wx, 2.2f, .22f, .85f, 1.1f, boundaryTrim, false, x / 8 % 3 == 0);
                TownRearWindow(wx, WorldDepth - .22f, 2.2f, boundaryTrim, x / 8 % 6 == 0);
            }
        }
        for (int z = 0; z < WorldDepth; z += 8)
        {
            float span = Mathf.Min(8, WorldDepth - z) + .12f;
            float cz = z + Mathf.Min(8, WorldDepth - z) * .5f;
            float westHeight = 4.5f + (z / 8 % 3) * .85f;
            float eastHeight = 4.7f + ((z / 8 + 1) % 3) * .75f;
            MakeCube("WestPerimeterBuilding", new Vector3(-1.2f, westHeight * .5f, cz), new Vector3(2.8f, westHeight, span), walls[z / 8 % 4]).GetComponent<Renderer>().material.mainTexture = facadeTexture;
            MakeCube("EastPerimeterBuilding", new Vector3(WorldWidth + 1.2f, eastHeight * .5f, cz), new Vector3(2.8f, eastHeight, span), walls[(z / 8 + 2) % 4]).GetComponent<Renderer>().material.mainTexture = facadeTexture;
            MakeCube("SidePerimeterRoof", new Vector3(-1.2f, westHeight + .06f, cz), new Vector3(3f, .12f, span + .15f), new Color(.08f, .11f, .14f));
            MakeCube("SidePerimeterRoof", new Vector3(WorldWidth + 1.2f, eastHeight + .06f, cz), new Vector3(3f, .12f, span + .15f), new Color(.08f, .11f, .14f));
        }
        MakeCube("ClosedStreetWest", new Vector3(1.05f, .45f, 4f), new Vector3(.55f, .9f, 5.8f), new Color(.35f, .31f, .26f));
        MakeCube("ClosedStreetEast", new Vector3(WorldWidth - 1.05f, .45f, 4f), new Vector3(.55f, .9f, 5.8f), new Color(.35f, .31f, .26f));
    }

    private void CreatePlayer()
    {
        playerObject = new GameObject("Player"); playerObject.transform.position = new Vector3(2.2f, .02f, 4.2f);
        lastSafePlayerPosition = playerObject.transform.position;
        playerObject.transform.SetParent(transform);
        controller = playerObject.AddComponent<CharacterController>();
        controller.height = 1.8f; controller.radius = .28f; controller.center = new Vector3(0f, .9f, 0f);
        controller.stepOffset = .35f; controller.slopeLimit = 50f; controller.skinWidth = .03f; controller.minMoveDistance = 0f;
        var cameraObject = new GameObject("FirstPersonCamera"); cameraObject.transform.SetParent(playerObject.transform); cameraObject.transform.localPosition = new Vector3(0, 1.62f, 0);
        playerCamera = cameraObject.AddComponent<Camera>(); playerCamera.fieldOfView = 70f; playerCamera.nearClipPlane = .03f;
        playerCamera.backgroundColor = new Color(.035f, .055f, .08f);
        playerCamera.clearFlags = CameraClearFlags.SolidColor;
        var flashlight = cameraObject.AddComponent<Light>(); flashlight.type = LightType.Spot; flashlight.range = 9f; flashlight.spotAngle = 58f; flashlight.intensity = 2f;
        // The story UI must remain clickable. Cursor lock begins only when gameplay starts.
    }

    private GameObject CreateStoryActor(string actorName, Vector3 position, Color coat)
    {
        GameObject actor = new GameObject(actorName); actor.transform.SetParent(transform); actor.transform.position = position;
        ActorPart(actor.transform, "Body", PrimitiveType.Capsule, new Vector3(0f, .94f, 0f), new Vector3(.52f, .64f, .34f), coat);
        ActorPart(actor.transform, "Head", PrimitiveType.Sphere, new Vector3(0f, 1.67f, 0f), new Vector3(.35f, .4f, .34f), new Color(.49f, .42f, .4f));
        ActorPart(actor.transform, "LeftArm", PrimitiveType.Cube, new Vector3(-.37f, 1.15f, 0f), new Vector3(.17f, .7f, .17f), coat);
        ActorPart(actor.transform, "RightArm", PrimitiveType.Cube, new Vector3(.37f, 1.15f, 0f), new Vector3(.17f, .7f, .17f), coat);
        ActorPart(actor.transform, "LeftLeg", PrimitiveType.Cube, new Vector3(-.14f, .4f, 0f), new Vector3(.2f, .8f, .21f), new Color(.14f, .16f, .18f));
        ActorPart(actor.transform, "RightLeg", PrimitiveType.Cube, new Vector3(.14f, .4f, 0f), new Vector3(.2f, .8f, .21f), new Color(.14f, .16f, .18f));
        return actor;
    }

    private void ActorPart(Transform parent, string partName, PrimitiveType shape, Vector3 localPosition, Vector3 scale, Color color)
    {
        GameObject part = GameObject.CreatePrimitive(shape); part.name = partName; part.transform.SetParent(parent);
        part.transform.localPosition = localPosition; part.transform.localScale = scale;
        part.GetComponent<Renderer>().material.color = color;
        Collider collider = part.GetComponent<Collider>(); if (collider != null) Destroy(collider);
    }

    private void CreateOpeningVisuals()
    {
        storyMan = CreateStoryActor("Protagonist_Cutscene", new Vector3(76.7f, 0f, 35f), new Color(.16f, .22f, .27f));
        storyWife = CreateStoryActor("Wife_Cutscene", new Vector3(78.2f, 0f, 35.2f), new Color(.43f, .23f, .32f));
        storyRobber = CreateStoryActor("Robber_Cutscene", new Vector3(3.7f, 0f, 3.6f), new Color(.27f, .14f, .14f));
        GameObject cameraObject = new GameObject("StoryCamera"); cameraObject.transform.SetParent(transform);
        storyCamera = cameraObject.AddComponent<Camera>(); storyCamera.fieldOfView = 63f;
        storyCamera.clearFlags = CameraClearFlags.SolidColor; storyCamera.backgroundColor = playerCamera.backgroundColor;
        playerCamera.enabled = false;
        AnimateStory();
    }

    private void AnimateStory()
    {
        storyMan.SetActive(storyIndex != 2); storyWife.SetActive(storyIndex == 0); storyRobber.SetActive(storyIndex == 1);
        if (storyIndex == 0)
        {
            storyMan.transform.position = new Vector3(76.7f, 0f, 35f - Mathf.Min(storyElapsed, 4f) * .17f);
            storyMan.transform.rotation = Quaternion.Euler(0f, 115f, 0f);
            storyWife.transform.rotation = Quaternion.Euler(0f, 245f, 0f);
            storyWife.transform.Find("RightArm").localRotation = Quaternion.Euler(0f, 0f, -42f);
            storyCamera.transform.position = new Vector3(71.5f + Mathf.Sin(storyElapsed * .25f) * .3f, 1.9f, 32.2f);
            storyCamera.transform.LookAt(new Vector3(77.2f, 1.15f, 35.2f));
        }
        else if (storyIndex == 1)
        {
            storyMan.transform.position = new Vector3(2.8f, 0f, 3.35f);
            storyMan.transform.rotation = Quaternion.Euler(Mathf.Min(storyElapsed * 22f, 65f), 30f, 0f);
            storyRobber.transform.position = new Vector3(3.7f - Mathf.Min(storyElapsed, 3f) * .12f, 0f, 3.6f);
            storyRobber.transform.rotation = Quaternion.Euler(0f, 245f, 0f);
            storyRobber.transform.Find("RightArm").localRotation = Quaternion.Euler(-45f - Mathf.Sin(storyElapsed * 4f) * 25f, 0f, 0f);
            storyCamera.transform.position = new Vector3(6.4f, 1.75f, 6f - Mathf.Min(storyElapsed, 4f) * .25f);
            storyCamera.transform.LookAt(new Vector3(2.6f, 1f, 2.8f));
        }
        else
        {
            storyCamera.transform.position = new Vector3(2.3f, .75f + Mathf.Sin(storyElapsed * .45f) * .06f, 3.05f);
            storyCamera.transform.LookAt(new Vector3(2.2f, .9f, 1.9f));
        }
    }

    private void CreateZombies()
    {
        Vector3[] positions = { new(16.5f, 0, 4.5f), new(27.5f, 0, 17.5f), new(39.5f, 0, 29.5f), new(52.5f, 0, 41f), new(70.5f, 0, 40.5f), new(70.5f, 0, 28.5f), new(60.5f, 0, 17.5f), new(77.5f, 0, 5.5f) };
        foreach (var p in positions) zombies.Add(new Zombie(p, this));
    }

    private void CreatePickups()
    {
        pickups.Add(new Pickup(new Vector3(22.2f, .35f, 4.5f), "AMMO", new Color(.8f, .45f, .1f), this));
        pickups.Add(new Pickup(new Vector3(55.3f, .35f, 29.5f), "BANDAGE", new Color(.45f, .8f, .3f), this));
    }

    private void Update()
    {
        if (smokeMode) { SmokeTick(); return; }
        if (phase == Phase.Story)
        {
            storyElapsed += Time.deltaTime;
            AnimateStory();
            if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.Space)) AdvanceStory();
            return;
        }
        if (phase == Phase.Encounter)
        {
            encounterElapsed += Time.deltaTime;
            if (wifeHead != null) wifeHead.localRotation = Quaternion.Euler(0f, Mathf.Lerp(0f, -65f, Mathf.Clamp01(encounterElapsed / 2f)), 0f);
            return;
        }
        if (phase != Phase.Playing) return;
        if (wakeTimer > 0f)
        {
            wakeTimer = Mathf.Max(0f, wakeTimer - Time.deltaTime);
            playerCamera.transform.localPosition = new Vector3(0f, Mathf.Lerp(1.62f, .42f, wakeTimer / 2.2f), 0f);
            return;
        }
        matchTime -= Time.deltaTime;
        if (matchTime <= 0) { Lose("TIME RAN OUT", "The evacuation convoy left without you."); return; }
        MovePlayer();
        GuardPlayerBounds();
        CheckHomeArrival();
        foreach (var z in zombies) z.Tick();
        foreach (var p in pickups) p.Tick();
        if (exitOpen && Vector3.Distance(playerObject.transform.position, evacPosition) < 1.15f) BeginEncounter();
        if (messageUntil < Time.time) message = "";
    }

    private void SmokeTick()
    {
        // Opt-in command-line check. It follows the street using CharacterController,
        // then checks story interactions. Normal player runs never enter this path.
        if (smokeRun == 1)
        {
            Lose("TEST LOSS", "Tested loss panel.");
            if (phase != Phase.Lost) { Debug.LogError("ZR_SMOKE FAIL loss"); Application.Quit(); return; }
            Debug.Log("ZR_SMOKE loss PASS"); smokeRun = 2; RestartRun(); return;
        }
        if (smokeRun == 2)
        {
            if (phase != Phase.Story || storyIndex != 0) Debug.LogError("ZR_SMOKE FAIL restart");
            else Debug.Log("ZR_SMOKE PASS full story route, win, loss, restart");
            Application.Quit(); return;
        }
        if (Time.time - smokeStartTime > 55f && smokeStep >= 3) { Debug.LogError($"ZR_SMOKE FAIL route timeout step={smokeStep} waypoint={smokeWaypoint} pos={playerObject.transform.position}"); Application.Quit(); return; }
        switch (smokeStep)
        {
            case 0: case 1: case 2:
                AdvanceStory(); smokeStep++;
                if (smokeStep == 3) { wakeTimer = 0f; smokeStartTime = Time.time; }
                break;
            case 3:
                if (!smokeBoundaryTested)
                {
                    controller.Move(Vector3.left * 5f);
                    if (playerObject.transform.position.x < .3f) { Debug.LogError("ZR_SMOKE FAIL west perimeter collision"); Application.Quit(); return; }
                    SmokeTeleport(new Vector3(10f, 0f, 1f)); controller.Move(Vector3.back * 5f);
                    if (playerObject.transform.position.z < .3f) { Debug.LogError("ZR_SMOKE FAIL north perimeter collision"); Application.Quit(); return; }
                    SmokeTeleport(new Vector3(10f, 0f, WorldDepth - 1f)); controller.Move(Vector3.forward * 5f);
                    if (playerObject.transform.position.z > WorldDepth - .3f) { Debug.LogError("ZR_SMOKE FAIL south perimeter collision"); Application.Quit(); return; }
                    SmokeTeleport(new Vector3(WorldWidth - 2f, 0f, 4f)); controller.Move(Vector3.right * 5f);
                    if (playerObject.transform.position.x > WorldWidth - .3f) { Debug.LogError("ZR_SMOKE FAIL east perimeter collision"); Application.Quit(); return; }
                    SmokeTeleport(new Vector3(-3f, -3f, 4f)); GuardPlayerBounds();
                    if (playerObject.transform.position.x < .3f || playerObject.transform.position.y < -1f) { Debug.LogError("ZR_SMOKE FAIL out-of-bounds recovery"); Application.Quit(); return; }
                    SmokeTeleport(new Vector3(74.35f, 0f, 39.55f)); controller.Move(Vector3.forward * 2.3f);
                    if (playerObject.transform.position.z > 40.3f) { Debug.LogError("ZR_SMOKE FAIL living/bedroom wall collision"); Application.Quit(); return; }
                    Debug.Log("ZR_SMOKE living/bedroom wall collision PASS");
                    SmokeTeleport(new Vector3(76.05f, 0f, 34.2f));
                    for (int pillarStep = 0; pillarStep < 20; pillarStep++)
                        controller.Move(Vector3.forward * .1f + Vector3.down * .01f);
                    if (playerObject.transform.position.z > 34.7f)
                    { Debug.LogError("ZR_SMOKE FAIL porch pillar collision at " + playerObject.transform.position); Application.Quit(); return; }
                    SmokeTeleport(new Vector3(77.5f, 0f, 34.2f));
                    for (int entryStep = 0; entryStep < 20; entryStep++)
                        controller.Move(Vector3.forward * .1f + Vector3.down * .01f);
                    if (playerObject.transform.position.z < 35.55f)
                    { Debug.LogError("ZR_SMOKE FAIL porch entrance blocked by new pillars at " + playerObject.transform.position); Application.Quit(); return; }
                    Debug.Log("ZR_SMOKE porch pillar solid and front entrance clear PASS");
                    SmokeTeleport(new Vector3(80f, 0f, 38.2f));
                    for (int garageStep = 0; garageStep < 40; garageStep++)
                        controller.Move(Vector3.right * .2f + Vector3.down * .01f);
                    if (playerObject.transform.position.x < 86.5f)
                    {
                        RaycastHit garageHit;
                        string hitName = Physics.Raycast(playerObject.transform.position + Vector3.up, Vector3.right, out garageHit, 3f)
                            ? garageHit.collider.name + " at " + garageHit.point : "none";
                        string nearby = "";
                        foreach (Collider candidate in Physics.OverlapSphere(new Vector3(84.8f, .9f, 38.2f), 1f))
                            nearby += candidate.name + ",";
                        Debug.LogError("ZR_SMOKE FAIL garage passage blocked at " + playerObject.transform.position + "; raycast=" + hitName + "; nearby=" + nearby);
                        Application.Quit(); return;
                    }
                    SmokeTeleport(new Vector3(88f, 0f, 37.4f)); controller.Move(Vector3.back * 3f);
                    if (playerObject.transform.position.z < 36.3f) { Debug.LogError("ZR_SMOKE FAIL garage front not sealed"); Application.Quit(); return; }
                    Debug.Log("ZR_SMOKE accessible garage and closed street door PASS");
                    SmokeTeleport(new Vector3(2.2f, 0f, 4.2f)); smokeBoundaryTested = true;
                    Debug.Log("ZR_SMOKE solid boundary and recovery PASS");
                }
                if (smokeWaypoint < smokeRoute.Length)
                {
                    Vector3 goal = smokeRoute[smokeWaypoint];
                    Vector3 before = playerObject.transform.position;
                    Vector3 delta = goal - before; delta.y = 0f;
                    if (delta.magnitude < .55f) { smokeWaypoint++; break; }
                    controller.Move(delta.normalized * Mathf.Min(9f * Time.deltaTime, delta.magnitude) + Vector3.down * 2f * Time.deltaTime);
                    smokeDistance += Vector3.Distance(before, playerObject.transform.position);
                }
                else
                {
                    CheckHomeArrival();
                    if (!homeReached) { Debug.LogError("ZR_SMOKE FAIL home unreachable"); Application.Quit(); return; }
                    Debug.Log($"ZR_SMOKE home PASS route={smokeDistance:F1}m walk-equivalent={smokeDistance / 1.8f:F1}s");
                    smokeStep++;
                }
                break;
            case 4:
                if (smokeInteriorWaypoint == 0 && SmokeWalkTo(new Vector3(77.5f, 0f, 41.5f), 5f)) smokeInteriorWaypoint++;
                else if (smokeInteriorWaypoint == 1 && SmokeWalkTo(suitcasePosition, 5f)) smokeInteriorWaypoint++;
                if (smokeInteriorWaypoint < 2) break;
                Interact(); smokeInteriorWaypoint = 0;
                if (homeSearchStep != 1) { Debug.LogError("ZR_SMOKE FAIL suitcase"); Application.Quit(); return; }
                smokeStep++; break;
            case 5:
                if (smokeInteriorWaypoint == 0 && SmokeWalkTo(new Vector3(77.5f, 0f, 41.5f), 5f)) smokeInteriorWaypoint++;
                else if (smokeInteriorWaypoint == 1 && SmokeWalkTo(scarfPosition, 5f)) smokeInteriorWaypoint++;
                if (smokeInteriorWaypoint < 2) break;
                Interact(); smokeInteriorWaypoint = 0;
                if (homeSearchStep != 2) { Debug.LogError("ZR_SMOKE FAIL scarf"); Application.Quit(); return; }
                smokeStep++; break;
            case 6:
                if (smokeInteriorWaypoint == 0 && SmokeWalkTo(new Vector3(77.5f, 0f, 41.5f), 5f)) smokeInteriorWaypoint++;
                else if (smokeInteriorWaypoint == 1 && SmokeWalkTo(radioPosition, 5f)) smokeInteriorWaypoint++;
                if (smokeInteriorWaypoint < 2) break;
                Interact(); smokeInteriorWaypoint = 0;
                if (!radioHeard) { Debug.LogError("ZR_SMOKE FAIL radio"); Application.Quit(); return; }
                Debug.Log("ZR_SMOKE home search and radio PASS"); smokeStep++; break;
            case 7:
                if (smokeEvacWaypoint < smokeEvacRoute.Length)
                {
                    Vector3 goal = smokeEvacRoute[smokeEvacWaypoint];
                    Vector3 before = playerObject.transform.position;
                    Vector3 delta = goal - before; delta.y = 0f;
                    if (delta.magnitude < .55f) { smokeEvacWaypoint++; break; }
                    controller.Move(delta.normalized * Mathf.Min(9f * Time.deltaTime, delta.magnitude) + Vector3.down * 2f * Time.deltaTime);
                    smokeDistance += Vector3.Distance(before, playerObject.transform.position);
                }
                else
                {
                    Interact();
                    if (!messageRead || !exitOpen) { Debug.LogError($"ZR_SMOKE FAIL tower position={playerObject.transform.position}"); Application.Quit(); return; }
                    Debug.Log($"ZR_SMOKE signal and delayed message PASS; full road travel={smokeDistance:F1}m walk-equivalent={smokeDistance / 1.8f:F1}s");
                    smokeStep++;
                }
                break;
            case 8:
                SmokeTeleport(evacPosition); BeginEncounter();
                if (phase != Phase.Encounter) { Debug.LogError("ZR_SMOKE FAIL encounter"); Application.Quit(); return; }
                smokeStep++; break;
            case 9:
                Win();
                if (phase != Phase.Won) { Debug.LogError("ZR_SMOKE FAIL win"); Application.Quit(); return; }
                Debug.Log("ZR_SMOKE evacuation and win PASS"); smokeRun = 1; RestartRun(); break;
        }
    }

    private void SmokeTeleport(Vector3 target)
    {
        controller.enabled = false;
        playerObject.transform.position = target + Vector3.up * .02f;
        controller.enabled = true;
    }

    private bool SmokeWalkTo(Vector3 goal, float speed)
    {
        Vector3 before = playerObject.transform.position;
        Vector3 delta = goal - before; delta.y = 0f;
        if (delta.magnitude < .8f) return true;
        controller.Move(delta.normalized * Mathf.Min(speed * Time.deltaTime, delta.magnitude) + Vector3.down * 2f * Time.deltaTime);
        smokeDistance += Vector3.Distance(before, playerObject.transform.position);
        return false;
    }

    private void MovePlayer()
    {
        yaw += Input.GetAxis("Mouse X") * 2.8f; pitch = Mathf.Clamp(pitch - Input.GetAxis("Mouse Y") * 2.8f, -80f, 80f);
        playerObject.transform.rotation = Quaternion.Euler(0, yaw, 0); playerCamera.transform.localRotation = Quaternion.Euler(pitch, 0, 0);
        Vector3 input = new(Input.GetAxis("Horizontal"), 0, Input.GetAxis("Vertical")); input = Vector3.ClampMagnitude(input, 1f);
        bool sprint = Input.GetKey(KeyCode.LeftShift) && stamina > 0 && input.sqrMagnitude > .01f;
        float speed = sprint ? 3.6f : 1.8f;
        if (sprint) stamina = Mathf.Max(0, stamina - Time.deltaTime * 28); else stamina = Mathf.Min(100, stamina + Time.deltaTime * 18);
        Vector3 desiredVelocity = playerObject.transform.TransformDirection(input) * speed;
        planarVelocity = Vector3.MoveTowards(planarVelocity, desiredVelocity, (controller.isGrounded ? 12f : 6f) * Time.deltaTime);
        if (controller.isGrounded && verticalVelocity < 0f) verticalVelocity = -2f; else verticalVelocity += -22f * Time.deltaTime;
        noiseRadius = input.sqrMagnitude > .01f ? (sprint ? 8f : 2.8f) : 0f;
        controller.Move((planarVelocity + Vector3.up * verticalVelocity) * Time.deltaTime);
        if (sprint) AlertSound(8f);
        if (Input.GetKeyDown(KeyCode.Escape)) { Cursor.lockState = CursorLockMode.None; Cursor.visible = true; }
        if (Input.GetKeyDown(KeyCode.E)) Interact(); if (Input.GetMouseButtonDown(0)) Shoot();
    }

    private void GuardPlayerBounds()
    {
        Vector3 p = playerObject.transform.position;
        if (p.y < -1f || p.x < .35f || p.z < .35f || p.x > WorldWidth - .35f || p.z > WorldDepth - .35f ||
            float.IsNaN(p.x) || float.IsNaN(p.y) || float.IsNaN(p.z))
        {
            controller.enabled = false;
            playerObject.transform.position = lastSafePlayerPosition + Vector3.up * .05f;
            controller.enabled = true;
            verticalVelocity = -2f; planarVelocity = Vector3.zero;
            ShowMessage("You stumble back from the edge of the neighborhood.", 3f);
        }
        else if (controller.isGrounded) lastSafePlayerPosition = p;
    }

    private void Interact()
    {
        if (hidden) { hidden = false; ShowMessage("You step back into the street.", 2f); return; }
        Vector3 here = playerObject.transform.position;
        if (homeReached && homeSearchStep == 0 && Vector3.Distance(here, suitcasePosition) < 1.3f)
        {
            homeSearchStep = 1; objectiveText = "Search home: her scarf";
            ShowMessage("Her suitcase is empty. She packed in a hurry. No note.", 5f); return;
        }
        if (homeReached && homeSearchStep == 1 && Vector3.Distance(here, scarfPosition) < 1.3f)
        {
            homeSearchStep = 2; objectiveText = "Tune the radio at home";
            ShowMessage("Her scarf was left behind. The radio crackles in the next room.", 5f); return;
        }
        if (homeReached && homeSearchStep >= 2 && !radioHeard && Vector3.Distance(here, radioPosition) < 1.45f)
        {
            radioHeard = true; objectiveText = "Reach the temporary network tower";
            ShowMessage("RADIO: Survivors to PIER 04. Temporary naval signal tower is coming online.", 6f);
            return;
        }
        if (radioHeard && !messageRead && Vector3.Distance(here, towerPosition) < 1.45f)
        {
            messageRead = true; exitOpen = true; objectiveText = "Reach PIER 04 evacuation";
            ShowMessage("Signal restored. Delayed message from your wife: " + ProvisionalWifeMessage, 8f);
            return;
        }
        foreach (var p in pickups) if (!p.taken && Vector3.Distance(playerObject.transform.position, p.position) < 1.1f)
        {
            p.Collect(); return;
        }
        if (bandages > 0 && health < 100) { bandages--; health = Mathf.Min(100, health + 35); ShowMessage("Bandaged your wounds.", 2f); return; }
        Vector2Int cell = CellAt(playerObject.transform.position); if (map.TryGetValue(cell, out var c) && c == 'H') { hidden = true; ShowMessage("Hidden. Stay still and let them pass.", 2f); } else ShowMessage("Move toward the current beacon.", 2f);
    }

    private void Shoot()
    {
        if (hidden) return; if (ammo <= 0) { ShowMessage("Empty. Shooting is a last resort.", 2f); return; } ammo--; Zombie hit = null; float nearest = 1.4f;
        foreach (var z in zombies) { float d = Vector3.Distance(playerObject.transform.position, z.root.transform.position); Vector3 dir = (z.root.transform.position - playerObject.transform.position).normalized; if (d < nearest && Vector3.Dot(playerCamera.transform.forward, dir) > .95f) { hit = z; nearest = d; } }
        if (hit != null) { hit.Kill(); ShowMessage("One down. The shot will bring friends.", 2f); } else ShowMessage("Shot fired. That sound carried.", 2f); AlertSound(10f);
    }

    internal void AlertSound(float radius) { foreach (var z in zombies) if (!z.dead && Vector3.Distance(playerObject.transform.position, z.root.transform.position) < radius) z.Alert(4f); }
    private void AlertPack(Zombie source)
    {
        foreach (var other in zombies)
            if (other != source && !other.dead && Vector3.Distance(source.root.transform.position, other.root.transform.position) < 7f)
                other.AlertFromPack();
    }
    internal bool IsHidden() => hidden;
    internal float NoiseRadius() => noiseRadius;
    internal Vector3 PlayerPosition() => playerObject.transform.position;
    private Vector3 ZombieSeparation(Zombie self)
    {
        Vector3 separation = Vector3.zero;
        const float minimumSpacing = .82f;
        foreach (var other in zombies)
        {
            if (other == self || other.dead || !other.root.activeSelf) continue;
            Vector3 away = self.root.transform.position - other.root.transform.position;
            away.y = 0f;
            float distance = away.magnitude;
            if (distance < minimumSpacing)
            {
                if (distance < .001f) away = Vector3.right;
                else away /= distance;
                separation += away * (minimumSpacing - distance) / minimumSpacing;
            }
        }
        return separation;
    }
    internal void Hurt(float amount) { health -= Mathf.CeilToInt(amount * Time.deltaTime); if (health <= 0) Lose("YOU WERE FOUND", "The horde followed the sound of your last mistake."); }
    internal bool IsBlocked(Vector3 p) { Vector2Int c = CellAt(p); return map.TryGetValue(c, out var v) && v == '1'; }
    private Vector2Int CellAt(Vector3 p) => new(Mathf.FloorToInt(p.x), Mathf.FloorToInt(p.z));
    internal void ShowMessage(string text, float seconds) { message = text; messageUntil = Time.time + seconds; }
    private void CheckHomeArrival()
    {
        if (homeReached || Vector3.Distance(playerObject.transform.position, homePosition) > 1.35f) return;
        homeReached = true;
        objectiveText = "Search home: empty suitcase";
        ShowMessage("The house is empty. Search her things for where she went.", 5f);
    }
    internal void Collect(string type)
    { if (type == "AMMO") { ammo += 2; ShowMessage("Scavenged 2 rounds.", 2f); } else if (type == "BANDAGE") { bandages++; ShowMessage("Found a bandage. Press E if hurt.", 2f); } }
    private void BeginPlay()
    {
        phase = Phase.Playing; wakeTimer = 2.2f;
        storyCamera.enabled = false; playerCamera.enabled = true;
        storyMan.SetActive(false); storyWife.SetActive(false); storyRobber.SetActive(false);
        playerCamera.transform.localPosition = new Vector3(0f, .42f, 0f);
        Cursor.lockState = CursorLockMode.Locked; Cursor.visible = false;
        ShowMessage("You climb out of the trash can. No signal. The dead are everywhere. Reach home.", 5f);
    }
    private void AdvanceStory()
    {
        if (lastStoryAdvanceFrame == Time.frameCount) return;
        lastStoryAdvanceFrame = Time.frameCount;
        storyIndex++;
        if (storyIndex >= storyTitles.Length) BeginPlay();
        else { storyElapsed = 0f; AnimateStory(); }
    }
    private void RestartRun()
    {
        Cursor.lockState = CursorLockMode.None; Cursor.visible = true;
        Destroy(gameObject);
        new GameObject("ZombieRush_Runtime").AddComponent<ZombieRushGame>();
    }
    private void BeginEncounter()
    {
        phase = Phase.Encounter; encounterElapsed = 0f;
        playerCamera.enabled = false; storyCamera.enabled = true;
        storyCamera.transform.position = evacPosition + new Vector3(-2.4f, 1.65f, -1.9f);
        storyCamera.transform.LookAt(encounterWife.transform.position + Vector3.up * 1.3f);
        Cursor.lockState = CursorLockMode.None; Cursor.visible = true;
    }
    private void Win() { phase = Phase.Won; endMessage = "You escaped PIER 04 alone. She had already turned. For one breath, your song made her remember. Then the horde closed in. The message from the tower told you what she could not say at home."; Cursor.lockState = CursorLockMode.None; Cursor.visible = true; }
    private void Lose(string title, string copy) { phase = Phase.Lost; endMessage = title + " — " + copy; Cursor.lockState = CursorLockMode.None; Cursor.visible = true; }

    private void OnGUI()
    {
        GUI.skin.label.fontSize = Mathf.Max(14, Screen.height / 55); GUI.skin.button.fontSize = Mathf.Max(14, Screen.height / 55);
        if (phase == Phase.Story) { DrawStory(); return; }
        if (phase == Phase.Playing) { DrawHud(); return; }
        if (phase == Phase.Encounter)
        {
            GUI.Box(new Rect(0f, Screen.height * .69f, Screen.width, Screen.height * .31f), "");
            GUI.Label(new Rect(Screen.width * .06f, Screen.height * .72f, Screen.width * .7f, 36), "PIER 04 — THE LAST LOOK");
            GUI.Label(new Rect(Screen.width * .06f, Screen.height * .78f, Screen.width * .7f, 85), "Your wife stands among the infected. You hum your song. She turns, almost herself. The horde hears you. The convoy door is open; you have to leave her.");
            if (GUI.Button(new Rect(Screen.width * .78f, Screen.height * .86f, Screen.width * .16f, 45), "ESCAPE ALONE")) Win();
            return;
        }
        GUI.Box(new Rect(Screen.width * .2f, Screen.height * .25f, Screen.width * .6f, Screen.height * .5f), ""); GUI.Label(new Rect(Screen.width * .25f, Screen.height * .31f, Screen.width * .5f, 60), phase == Phase.Won ? "YOU SURVIVED" : "SURVIVAL FAILED");
        GUI.Label(new Rect(Screen.width * .25f, Screen.height * .43f, Screen.width * .5f, 120), endMessage);
        if (GUI.Button(new Rect(Screen.width * .4f, Screen.height * .7f, Screen.width * .2f, 45), "PLAY AGAIN")) RestartRun();
    }
    private void DrawStory()
    {
        GUI.Box(new Rect(0f, 0f, Screen.width, Screen.height * .08f), "");
        GUI.Box(new Rect(0f, Screen.height * .68f, Screen.width, Screen.height * .32f), "");
        GUI.Label(new Rect(Screen.width * .07f, Screen.height * .72f, Screen.width * .62f, 40), storyTitles[storyIndex]);
        GUI.Label(new Rect(Screen.width * .07f, Screen.height * .79f, Screen.width * .68f, 90), storyCopy[storyIndex]);
        if (GUI.Button(new Rect(Screen.width * .79f, Screen.height * .86f, Screen.width * .14f, 45), "CONTINUE")) AdvanceStory();
    }
    private string NavigationHint()
    {
        Vector3 here = playerObject.transform.position;
        Vector3 target;
        string place;
        if (!homeReached)
        {
            if (here.x < 40f && here.z < 8f) { target = new Vector3(42.5f, 0f, 4f); place = "CROSS STREET"; }
            else if (here.x < 45f && here.z < 27f) { target = new Vector3(42.5f, 0f, 29f); place = "MIDDLE LANE"; }
            else if (here.x < 75f) { target = new Vector3(77.5f, 0f, 29f); place = "HOME LANE"; }
            else { target = homePosition; place = "HOME ENTRANCE"; }
        }
        else if (homeSearchStep == 0) { target = suitcasePosition; place = "BEDROOM SUITCASE (E)"; }
        else if (homeSearchStep == 1) { target = scarfPosition; place = "KITCHEN SCARF (E)"; }
        else if (!radioHeard) { target = radioPosition; place = "HALL RADIO (E)"; }
        else if (!messageRead)
        {
            if (here.x < 83f && here.z > 31f) { target = new Vector3(77.5f, 0f, 29f); place = "EVAC ROUTE"; }
            else if (here.x < 203f) { target = new Vector3(205.5f, 0f, 29f); place = "SERVICE ROAD"; }
            else { target = towerPosition; place = "SIGNAL TOWER (E)"; }
        }
        else { target = evacPosition; place = "PIER 04"; }
        Vector3 direction = target - here; direction.y = 0f;
        float distance = direction.magnitude;
        direction.Normalize();
        float forward = Vector3.Dot(playerObject.transform.forward, direction);
        float side = Vector3.Cross(playerObject.transform.forward, direction).y;
        string bearing = forward > .75f ? "AHEAD" : forward < -.75f ? "BEHIND" : side > 0f ? "RIGHT" : "LEFT";
        return place + "  " + Mathf.RoundToInt(distance) + "m  " + bearing;
    }
    private void DrawHud()
    { string state = hidden ? "HIDDEN" : zombies.Exists(z => z.alerted) ? "HUNTED" : noiseRadius > 0 ? "LOUD" : "SILENT"; GUI.Label(new Rect(22, 20, 700, 45), "OBJECTIVE  " + objectiveText); GUI.Label(new Rect(22, 58, 700, 30), NavigationHint()); GUI.Label(new Rect(Screen.width - 180, 20, 150, 45), "TIME  " + Mathf.FloorToInt(matchTime / 60).ToString("00") + ":" + Mathf.CeilToInt(matchTime % 60).ToString("00")); GUI.Label(new Rect(22, Screen.height - 70, 600, 45), state + "     AMMO " + ammo + "     BANDAGES " + bandages + "     HEALTH " + health); GUI.Label(new Rect(22, Screen.height - 35, 800, 30), "WASD move · Shift sprint · E hide/interact/heal · Click shoot · Esc release mouse"); if (!string.IsNullOrEmpty(message)) GUI.Label(new Rect(Screen.width * .3f, Screen.height - 135, Screen.width * .5f, 90), message); }

    private GameObject MakeCube(string name, Vector3 pos, Vector3 scale, Color color)
    { GameObject o = GameObject.CreatePrimitive(PrimitiveType.Cube); o.name = name; o.transform.SetParent(transform); o.transform.position = pos; o.transform.localScale = scale; var r = o.GetComponent<Renderer>(); r.material.color = color; return o; }

    private class Zombie
    {
        internal GameObject root; internal bool dead, alerted; private float alertTime, deathTimer, attackCooldown; private readonly float speed; private readonly ZombieRushGame game; private Animator animator; private CharacterController controller; private string currentMotion;
        private const string AabPrefabPath = "Assets/ZombieMale_AAB/Prefabs/ZombieMale_AAB.prefab";
        private const string PxltigerControllerPath = "Assets/Zombie/Animations/Zombie.controller";
        internal Zombie(Vector3 position, ZombieRushGame owner)
        {
            game = owner; speed = Random.Range(.72f, .9f); root = new GameObject("Zombie_3D"); root.transform.position = new Vector3(position.x, .02f, position.z); root.transform.SetParent(owner.transform);
            controller = root.AddComponent<CharacterController>(); controller.height = 1.8f; controller.radius = .3f; controller.center = new Vector3(0f, .9f, 0f); controller.stepOffset = .3f; controller.slopeLimit = 50f; controller.skinWidth = .03f;
            bool animatedModelLoaded = TryCreateImportedZombie();
            if (!animatedModelLoaded) CreatePrimitiveFallback();
        }
        private bool TryCreateImportedZombie()
        {
            ZombieVisualConfig config = Resources.Load<ZombieVisualConfig>("ZombieVisualConfig");
            GameObject prefab = config != null ? config.zombiePrefab : null;
            RuntimeAnimatorController controller = config != null ? config.animationController : null;
#if UNITY_EDITOR
            if (prefab == null) prefab = AssetDatabase.LoadAssetAtPath<GameObject>(AabPrefabPath);
            if (controller == null) controller = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(PxltigerControllerPath);
#endif
            if (prefab == null || controller == null)
            {
                if (!game.visualValidationLogged) { Debug.LogWarning("Zombie visual config is incomplete; using primitive fallback."); game.visualValidationLogged = true; }
                return false;
            }
            GameObject model = Object.Instantiate(prefab, root.transform);
            model.name = "ZombieMale_AAB_Animated"; model.transform.localPosition = Vector3.zero; model.transform.localRotation = Quaternion.identity; model.transform.localScale = Vector3.one;
            animator = model.GetComponentInChildren<Animator>();
            if (animator == null || animator.avatar == null || !animator.avatar.isValid || !animator.avatar.isHuman)
            {
                if (!game.visualValidationLogged) { Debug.LogWarning("AAB zombie Avatar is not a valid Humanoid avatar; using primitive fallback."); game.visualValidationLogged = true; }
                Object.Destroy(model); animator = null; return false;
            }
            animator.runtimeAnimatorController = controller;
            // The Pxltiger clips are authored in-place for gameplay. Do not let
            // imported root motion move the visual hierarchy off the grounded
            // CharacterController or through walls.
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            AlignModelFeet(model);
            if (!game.visualValidationLogged)
            {
                string[] requiredStates = { "Z_Idle", "Z_Run_InPlace", "Z_Attack", "Z_FallingForward" };
                bool allStatesPresent = true;
                foreach (string state in requiredStates) allStatesPresent &= animator.HasState(0, Animator.StringToHash("Base Layer." + state));
                Debug.Log($"Zombie visual validation: prefab={prefab.name}, avatarHumanoid={animator.avatar.isHuman}, avatarValid={animator.avatar.isValid}, controller={controller.name}, requiredStatesPresent={allStatesPresent}, rootMotionDisabled={!animator.applyRootMotion}");
                game.visualValidationLogged = true;
            }
            PlayMotion("Z_Idle");
            return true;
        }
        private void AlignModelFeet(GameObject model)
        {
            Renderer[] renderers = model.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0) return;
            Bounds bounds = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++) bounds.Encapsulate(renderers[i].bounds);
            model.transform.position += Vector3.up * (.02f - bounds.min.y);
        }
        private void CreatePrimitiveFallback()
        { MakePart("Body", new Vector3(0,.7f,0), new Vector3(.5f,1.4f,.44f), new Color(.2f,.35f,.25f)); MakePart("Head", new Vector3(0,1.55f,0), new Vector3(.44f,.5f,.4f), new Color(.32f,.42f,.32f)); MakePart("Arm_L", new Vector3(-.34f,.82f,0), new Vector3(.16f,1f,.16f), new Color(.2f,.35f,.25f)); MakePart("Arm_R", new Vector3(.34f,.82f,0), new Vector3(.16f,1f,.16f), new Color(.2f,.35f,.25f)); }
        private void MakePart(string n, Vector3 p, Vector3 s, Color c) { var o = GameObject.CreatePrimitive(PrimitiveType.Cube); o.name = n; o.transform.SetParent(root.transform); o.transform.localPosition = p; o.transform.localScale = s; o.GetComponent<Renderer>().material.color = c; }
        private void PlayMotion(string stateName, bool restart = false)
        {
            if (animator == null || (!restart && currentMotion == stateName)) return;
            int stateHash = Animator.StringToHash("Base Layer." + stateName);
            if (!animator.HasState(0, stateHash)) return;
            if (restart) animator.Play(stateHash, 0, 0f);
            else animator.CrossFadeInFixedTime(stateHash, .12f);
            currentMotion = stateName;
        }
        internal void Alert(float seconds) { if (dead) return; bool firstAlert = !alerted; if (firstAlert) PlayMotion("Z_Run_InPlace"); alerted = true; alertTime = Mathf.Max(alertTime, seconds); if (firstAlert) game.AlertPack(this); }
        internal void AlertFromPack() { if (dead) return; if (!alerted) PlayMotion("Z_Run_InPlace"); alerted = true; alertTime = Mathf.Max(alertTime, 3f); }
        internal void Kill() { dead = true; deathTimer = 1.2f; PlayMotion("Z_FallingForward"); }
        internal void Tick()
        {
            if (dead) { deathTimer -= Time.deltaTime; if (deathTimer <= 0f) root.SetActive(false); return; }
            attackCooldown -= Time.deltaTime;
            Vector3 toPlayer = game.PlayerPosition() - root.transform.position; toPlayer.y = 0f;
            float d = toPlayer.magnitude;
            if (d < 5f && !game.IsHidden()) Alert(3.5f);
            if (game.NoiseRadius() > 0 && d < game.NoiseRadius()) Alert(3f);
            if (!alerted) { PlayMotion("Z_Idle"); return; }
            alertTime -= Time.deltaTime;
            if (alertTime <= 0f && d > 5f) { alerted = false; PlayMotion("Z_Idle"); return; }
            if (d < .9f)
            {
                root.transform.forward = toPlayer.sqrMagnitude > .001f ? toPlayer.normalized : root.transform.forward;
                if (attackCooldown <= 0f) { PlayMotion("Z_Attack", true); attackCooldown = 1.05f; game.Hurt(28f); }
                return;
            }
            if (attackCooldown <= 0f || currentMotion != "Z_Attack") PlayMotion("Z_Run_InPlace");
            Vector3 direction = toPlayer.normalized;
            Vector3 separation = game.ZombieSeparation(this);
            Vector3 preferredDirection = direction + separation * 2.2f;
            if (preferredDirection.sqrMagnitude < .001f) preferredDirection = direction;
            preferredDirection.y = 0f;
            preferredDirection.Normalize();
            Vector3 moveDirection = preferredDirection;
            float step = speed * Time.deltaTime;
            if (!CanMove(moveDirection, step))
            {
                Vector3 side = new Vector3(-preferredDirection.z, 0f, preferredDirection.x);
                Vector3[] escapeDirections = {
                    side,
                    -side,
                    (preferredDirection + side).normalized,
                    (preferredDirection - side).normalized,
                    (-preferredDirection + side).normalized,
                    (-preferredDirection - side).normalized
                };
                moveDirection = Vector3.zero;
                foreach (Vector3 candidate in escapeDirections)
                {
                    if (CanMove(candidate, step)) { moveDirection = candidate; break; }
                }
            }
            if (moveDirection.sqrMagnitude > .001f)
            {
                root.transform.forward = moveDirection;
                Vector3 motion = moveDirection * speed * Time.deltaTime;
                if (controller != null) controller.Move(motion + Vector3.down * 2f * Time.deltaTime); else root.transform.position += motion;
            }
        }
        private bool CanMove(Vector3 direction, float distance)
        {
            Vector3 next = root.transform.position + direction * distance;
            if (game.IsBlocked(next)) return false;
            Vector3 bottom = root.transform.position + Vector3.up * .25f;
            Vector3 top = root.transform.position + Vector3.up * 1.55f;
            if (Physics.CapsuleCast(bottom, top, .26f, direction, out RaycastHit hit, distance + .04f, ~0, QueryTriggerInteraction.Ignore))
                return hit.transform.IsChildOf(root.transform);
            return true;
        }
    }
    private class Pickup
    {
        internal Vector3 position; internal bool taken; private readonly string type; private readonly GameObject visual; private readonly ZombieRushGame game;
        internal Pickup(Vector3 p, string t, Color c, ZombieRushGame owner) { position=p;type=t;game=owner;visual=game.MakeCube(type,p,new Vector3(.25f,.5f,.25f),c); }
        internal void Tick() { if (!taken && Vector3.Distance(game.PlayerPosition(), position) < .8f) game.ShowMessage("Press E to scavenge", .3f); }
        internal void Collect() { if (taken)return;taken=true;visual.SetActive(false);game.Collect(type); }
    }
}
