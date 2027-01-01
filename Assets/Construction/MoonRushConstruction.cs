using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.TextCore.LowLevel;
using UnityEngine.UI;

public sealed partial class MoonRushConstruction : MonoBehaviour
{
    [SerializeField] Camera mapCamera;
    [SerializeField] Terrain terrain;
    [SerializeField] Font font;
    [SerializeField] Shader fontShader;
    [SerializeField] TMP_FontAsset fallbackFont;
    [SerializeField] Texture2D hammerIcon;
    [SerializeField] Material previewMaterial;
    [SerializeField, Min(10f)] float landingHazardRadius = 49f;
    [SerializeField, Min(10f)] float solarConnectionRadius = 120f;
    [SerializeField] BuildingDefinition[] buildings;

    static readonly Color Panel = new Color32(16, 24, 35, 249);
    static readonly Color Card = new Color32(24, 35, 48, 255);
    static readonly Color Accent = new Color32(104, 232, 213, 255);
    static readonly Color Light = new Color32(232, 242, 247, 255);
    static readonly Color Muted = new Color32(161, 181, 195, 255);
    static readonly Color Invalid = new Color(.96f, .26f, .26f, .58f);
    static readonly Color Valid = new Color(.16f, .86f, .57f, .52f);
    const float InspectionWidth = 428f;
    const float InspectionHeight = 476f;

    readonly List<BuildingInstance> placed = new List<BuildingInstance>();
    readonly List<RaycastResult> uiHits = new List<RaycastResult>();
    readonly Dictionary<BuildingDefinition,(Button button,TextMeshProUGUI status)> selectionButtons =
        new Dictionary<BuildingDefinition,(Button,TextMeshProUGUI)>();
    readonly Dictionary<BuildingDefinition, Texture> catalogRenders = new Dictionary<BuildingDefinition, Texture>();
    readonly Dictionary<BuildingInstance, Texture> inspectionImages = new Dictionary<BuildingInstance, Texture>();
    readonly List<PressureCorridor> corridors = new List<PressureCorridor>();
    readonly HashSet<Transform> occupiedPorts = new HashSet<Transform>();
    readonly Dictionary<Transform, GameObject> portCaps = new Dictionary<Transform, GameObject>();
    PressureRoute.Anchor corridorFirst;
    PressureRoute.Anchor routeTarget;
    readonly Dictionary<Transform, (BuildingInstance building, Image marker)> portMarkers =
        new Dictionary<Transform, (BuildingInstance, Image)>();
    Vector3 routePointer;
    string routeFailure;
    Button removeBuildingButton;
    TextMeshProUGUI removeBuildingLabel;
    readonly Dictionary<BuildingInstance, SolarPowerCable> powerCables = new Dictionary<BuildingInstance, SolarPowerCable>();
    Material solarZoneMaterial, landingHazardMaterial;
    LandingHazard landingHazard;
    Vector3 hazardCenter = new Vector3(float.PositiveInfinity,0f,0f);

    const string LandingWarningText = "Не рекомендуется строить рядом с посадочной площадкой. При посадке ракеты возможно повреждение сооружений";
    readonly List<PressureNetwork.Edge> networkEdges = new List<PressureNetwork.Edge>();
    Vector3[] proposedRoute;
    Coroutine pendingRoute;
    readonly Dictionary<Transform, (Vector3[] route, string failure)> routeCache =
        new Dictionary<Transform, (Vector3[], string)>();
    readonly List<PressureCorridor> previewCorridors = new List<PressureCorridor>();
    bool routePreviewDirty = true;
    int selectionFrame;
    TerrainFoundation previewFooting;
    Vector3 lastFootingPosition;
    Vector3 sampledHit, sampledOrigin;
    string sampledFailure;
    bool sampledPlacement, sampledValid;
    public IReadOnlyList<PressureCorridor> Connections => corridors;
    public IReadOnlyList<PressureNetwork.Edge> PressureGraph => networkEdges;
    public bool TryFindPressurePath(BuildingInstance from, BuildingInstance to, out Vector3[] waypoints) =>
        PressureNetwork.TryFindPath(from, to, networkEdges, out waypoints);
    TerrainCollider surface;
    GraphicRaycaster raycaster;
    Canvas hudCanvas;
    RectTransform panel;
    RectTransform inspectionPanel;
    ScrollRect inspectionScroll;
    TextMeshProUGUI inspectionTitle;
    TextMeshProUGUI inspectionDescription,inspectionPower,inspectionStock,landingHint;
    TextMeshProUGUI inspectionCharacteristics;
    RawImage inspectionImage;
    BuildingInstance inspectedBuilding;
    LineRenderer inspectionOutline;
    Material inspectionTint;
    int thumbnailStageIndex, lastThumbnailFrame=-1;
    TextMeshProUGUI feedback;
    TMP_FontAsset uiFont;
    bool ownsUiFont;
    GameObject hudRoot;
    readonly List<Material> ghostMaterials = new List<Material>();
    readonly List<RenderTexture> thumbnails = new List<RenderTexture>();
    Material tint;
    BuildingDefinition selection;
    GameObject preview;
    LineRenderer previewOutline;
    Quaternion placementFacing, defaultPlacementFacing, lastFootingFacing;
    DockingInsertion plannedInsertion;
    PressureCorridor sampledCorridor;


    public int TotalHousingCapacity
    {
        get
        {
            int total = 0;
            foreach (BuildingInstance building in placed)
                if (building != null && building.Status == BuildingStatus.Built) total += building.Capacity;
            return total;
        }
    }

    void Awake()
    {
        if (mapCamera == null || terrain == null || previewMaterial == null ||
            !terrain.TryGetComponent(out surface)) return;
        // Resolve the project font before TMP begins its first canvas layout pass.
        var builtInFont=TMP_Settings.defaultFontAsset;
        if(!PrepareUiFont(fallbackFont)) fallbackFont=Resources.Load<TMP_FontAsset>("LiberationSans Fallback");
        if(!PrepareUiFont(fallbackFont)) fallbackFont=builtInFont;
        if(font!=null)
            uiFont=TMP_FontAsset.CreateFontAsset(font,90,9,GlyphRenderMode.SDFAA,1024,1024);
        ownsUiFont=uiFont!=null;
        if(ownsUiFont && fontShader!=null && uiFont.material!=null) uiFont.material.shader=fontShader;
        if(!PrepareUiFont(uiFont))
        {
            ReleaseUiFont();
            uiFont=fallbackFont;
        }
        if(!PrepareUiFont(uiFont))
        {
            Debug.LogError("MOON RUSH: не удалось загрузить шрифт интерфейса.",this);
            return;
        }
        tint = new Material(previewMaterial);
        InitializePerformance();
        CreateInterface();
    }

    void Update()
    {
        if (raycaster == null || !countryChosen) return;
        TickOperations();
        UpdateGridAndLights();
        TickFixedSimulation();
        TickHud();
        TickTravel();
        UpdateLunarNavigationScale();
        UpdateStatisticsScale();
        UpdateSubjectProfile();
        TickWorldSave();
        if(catalogOpen && (catalogInfo==null || !catalogInfo.gameObject.activeSelf) && Input.GetKeyDown(KeyCode.Escape))
        {
            SetCatalogOpen(false);
            return;
        }
        if(travelScreen!=0) return;
        if(colonyPanel!=null && colonyPanel.gameObject.activeSelf)
        {
            if(Input.GetKeyDown(KeyCode.Escape)) SetDashboardOpen(false);
            return;
        }
        if(catalogInfo!=null && catalogInfo.gameObject.activeSelf)
        {
            if(Input.GetKeyDown(KeyCode.Escape)) CloseCatalogInfo();
            return;
        }
        if((selection!=null || pipeMode) && !HasLivingConstructionCrew())
        {
            Cancel();
            Notify(NoticeKind.Warning,ConstructionCrewWarning);
            return;
        }
        if (pipeMode)
        {
            UpdatePipes();
            return;
        }
        if (inspectionPanel.gameObject.activeSelf) UpdateInspectionScale();
        RefreshExpeditionCard();
        RefreshPipeCard();
        if (selection == null)
        {
            if (Input.GetMouseButtonDown(0)) TryInspectBuilding();
            return;
        }
        if (Time.frameCount == selectionFrame) return;
        if (Input.GetKeyDown(KeyCode.Escape) || Input.GetMouseButtonDown(1))
        {
            Cancel();
            return;
        }

        if (selection.kind == BuildingKind.PressureCorridor)
        {
            UpdateCorridor();
            return;
        }

        Vector3 pointer = Input.mousePosition;
        Rect viewport = mapCamera.pixelRect;
        if (!viewport.Contains(pointer) || IsOverInterface(pointer) ||
            !surface.Raycast(mapCamera.ScreenPointToRay(pointer), out RaycastHit hit, mapCamera.farClipPlane))
        {
            preview.SetActive(false);
            if (prospectiveSolarRing != null) prospectiveSolarRing.gameObject.SetActive(false);
            SetHazardVisible(false);
            feedback.text = "Выберите место на лунной поверхности   ·   Esc или ПКМ — отмена";
            return;
        }

        bool click = Input.GetMouseButtonDown(0);
        Vector3 placementPoint = hit.point;
        PressureCorridor insertionTarget = null;
        if (selection.kind == BuildingKind.DockingNode && Physics.Raycast(mapCamera.ScreenPointToRay(pointer),
            out RaycastHit corridorHit, mapCamera.farClipPlane, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
        {
            insertionTarget = corridorHit.collider.GetComponentInParent<PressureCorridor>();
            if (insertionTarget != null) placementPoint = corridorHit.point;
        }
        float sampleStep = selection.kind == BuildingKind.SolarStation ? .65f : .15f;
        if (!sampledPlacement || click || sampledCorridor != insertionTarget ||
            (sampledHit - placementPoint).sqrMagnitude > sampleStep * sampleStep)
        {
            plannedInsertion = null;
            placementFacing = defaultPlacementFacing;
            sampledOrigin = hit.point;
            if (insertionTarget == null)
                sampledValid = CanPlace(selection, hit.point, out sampledOrigin, out sampledFailure);
            else
            {
                sampledValid = DockingInsertion.TryPlan(terrain, selection, insertionTarget, placementPoint,
                    out DockingInsertion plan, out sampledFailure);
                if (sampledValid)
                {
                    placementFacing = plan.Facing;
                    sampledValid = CanPlace(selection, plan.Origin, out sampledOrigin, out sampledFailure, insertionTarget);
                    if (sampledValid) plannedInsertion = plan;
                }
            }
            sampledHit = placementPoint;
            sampledCorridor = insertionTarget;
            sampledPlacement = true;
        }
        bool valid = sampledValid;
        Vector3 origin = sampledOrigin;
        string reason = sampledFailure;
        if (prospectiveSolarRing != null && (!prospectiveSolarRing.gameObject.activeSelf ||
            (prospectiveSolarCenter - origin).sqrMagnitude > 1f))
        {
            prospectiveSolarCenter = origin;
            PlaceRing(prospectiveSolarRing, origin, solarConnectionRadius, 110, .25f);
            prospectiveSolarRing.gameObject.SetActive(true);
        }
        if (preview.TryGetComponent(out LunarLandingPad previewPad))
        {
            if (!previewPad.FitRamp(terrain, origin, placementFacing, false) && valid)
            {
                valid = false;
                reason = "Спуску мешает уклон или неровность грунта";
            }
            Rect ramp = LunarLandingPad.RampFootprint;
            Vector2 toes = previewPad.RampToeHeights;
            previewOutline.SetPosition(0, new Vector3(ramp.xMin, toes.x + .16f, ramp.yMax));
            previewOutline.SetPosition(1, new Vector3(ramp.xMax, toes.y + .16f, ramp.yMax));
        }
        CargoHangarRamp cargoRamp = preview.GetComponentInChildren<CargoHangarRamp>(true);
        if (cargoRamp != null && !cargoRamp.Fit(terrain, origin, placementFacing, false) && valid)
        {
            valid = false;
            reason = "Пандусу ангара мешает рельеф";
        }
        BuildingInstance landing = LandingPad();
        bool inHazard = landing != null && LandingHazard.Overlaps(landing.transform.position, landingHazardRadius,
            origin, selection.footprintRadius);
        if (selection.kind == BuildingKind.LandingPad) SetHazardVisible(true,false,origin);
        else SetHazardVisible(inHazard);
        preview.transform.SetPositionAndRotation(origin, placementFacing);
        preview.SetActive(true);
        if (previewFooting != null)
        {
            previewFooting.gameObject.SetActive(valid);
            if (valid && ((origin - lastFootingPosition).sqrMagnitude > .04f || lastFootingFacing != placementFacing))
            {
                previewFooting.Fit(terrain, selection.kind);
                lastFootingPosition = origin;
                lastFootingFacing = placementFacing;
            }
        }
        Color perimeter = valid ? Valid : Invalid;
        perimeter.a = .95f;
        tint.SetColor("_Tint", perimeter);
        feedback.text = valid
            ? (plannedInsertion == null ? "Левый клик — установить" : "Левый клик — вставить узел в коридор") +
                "    ·    Esc или ПКМ — отмена"
            : reason + "    ·    Esc или ПКМ — отмена";
        if(valid && selection.kind==BuildingKind.MaterialsStation)
            feedback.text=$"Эффективность добычи: {MiningEfficiency(origin):P0} · "+feedback.text;
        if(click && !valid && !string.IsNullOrEmpty(reason))
            Notify(NoticeKind.Warning,"Невозможно построить сооружение. "+reason);
        long price=LunarEconomy.ConstructionPrice(selection.kind);
        feedback.text+=" · "+Cash(price);
        if (valid && click && Available(selection) && CanPay(price))
        {
            GameObject instance = Instantiate(selection.prefab, origin, placementFacing, transform);
            if (instance.TryGetComponent(out LunarLandingPad pad))
                pad.FitRamp(terrain, origin, placementFacing, true);
            if (instance.GetComponentInChildren<CargoHangarRamp>() is CargoHangarRamp builtRamp)
                builtRamp.Fit(terrain, origin, placementFacing, true);
            if (selection.kind is not (BuildingKind.LandingPad or BuildingKind.UnitedStatesFlag))
                TerrainFoundation.Add(instance, instance.GetComponent<MeshRenderer>().sharedMaterials[2])
                    .Fit(terrain, selection.kind);
            instance.name = selection.title;
            if(selection.kind is BuildingKind.UnitedStatesFlag or BuildingKind.LunarAirport) instance.SetActive(true);
            var state = instance.AddComponent<BuildingInstance>();
            state.Initialize(selection, BuildingStatus.Built);
            if(selection.kind==BuildingKind.LunarAirport) state.AirportId=System.Guid.NewGuid().ToString("N");
            state.RequiredWorkers=CrewRequirement(selection.kind);
            state.StaffEfficiency=state.RequiredWorkers>0?0f:1f;
            placed.Add(state);
            state.PaidCost=price;
            RecordMoney(selection.title,LunarEconomy.Category.Construction,-price);
            if(selection.kind==BuildingKind.LunarAirport) ArchiveNotice(NoticeKind.Positive,"Лунный аэропорт построен.");
            AddPortCaps(state);
            AddIndustrySockets(state);
            ShowDepositsForMining(state);
            if (selection.kind == BuildingKind.SolarStation || selection.kind == BuildingKind.CommandPost)
                QueueSolarWiring();
            if (plannedInsertion != null) InsertDockingNode(state, plannedInsertion);
            EnsureHangarCables();
            RefreshCableCrossings();
            RefreshPower();
            RefreshButtons();
            Cancel();
        }
    }

    void UpdateCorridor()
    {
        Vector3 pointer = Input.mousePosition;
        if (!mapCamera.pixelRect.Contains(pointer) || IsOverInterface(pointer))
        {
            SetHazardVisible(false);
            ClearRoutePreview();
            routePreviewDirty = true;
            return;
        }
        bool click = Input.GetMouseButtonDown(0);
        bool hitWorld = Physics.Raycast(mapCamera.ScreenPointToRay(pointer), out RaycastHit hit,
            mapCamera.farClipPlane, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        BuildingInstance hovered = hitWorld ? hit.collider.GetComponentInParent<BuildingInstance>() : null;
        BuildingInstance landing = LandingPad();
        SetHazardVisible(landing != null && hitWorld && LandingHazard.Overlaps(landing.transform.position,
            landingHazardRadius, hit.point, PressureCorridor.HalfWidth));
        PressureRoute.Anchor target = PickPort(pointer);
        if (!corridorFirst.Exists)
        {
            feedback.text = "Выберите метку свободного шлюза · Esc или ПКМ — отмена";
            if (click && target.Exists) corridorFirst = target;
            else if (click && hovered == null) Cancel();
            return;
        }

        if (routeTarget.Port != target.Port)
        {
            StopRouteSearch();
            routeTarget = target;
            proposedRoute = null;
            routePreviewDirty = true;
            if (target.Exists)
            {
                if (routeCache.TryGetValue(target.Port, out var result))
                {
                    proposedRoute = result.route;
                    routeFailure = result.failure;
                }
                else pendingRoute = StartCoroutine(FindRoute(target, target.Port));
            }
        }
        if (pendingRoute != null)
        {
            ClearRoutePreview();
            feedback.text = "Поиск проходимого маршрута…";
            return;
        }

        Vector3[] route = proposedRoute;
        if (route != null && landing != null)
            for (int i = 1; i < route.Length; i++)
                if (PressureCorridor.DistanceToSegment(landing.transform.position, route[i-1], route[i]) <
                    landingHazardRadius+PressureCorridor.HalfWidth)
                {
                    SetHazardVisible(true);
                    break;
                }
        if (route != null && routePreviewDirty)
        {
            ShowRoutePreview(route, true);
            routePreviewDirty = false;
        }
        if (route == null)
        {
            if (target.Exists || hitWorld)
            {
                Vector3 point = target.Exists ? target.Position : hit.point + Vector3.up * 2.35f;
                if (routePreviewDirty || previewCorridors.Count == 0 || (point - routePointer).sqrMagnitude > .64f)
                {
                    routePointer = point;
                    ClearRoutePreview();
                    if ((point - corridorFirst.Position).sqrMagnitude > 1f)
                        ShowRoutePreview(new[] { corridorFirst.Position, point }, false);
                    routePreviewDirty = false;
                }
            }
            else
            {
                ClearRoutePreview();
                routePreviewDirty = true;
            }
            feedback.text = target.Exists ? routeFailure :
                "Выберите второй шлюз. Для развилки установите соединительный узел.";
            return;
        }

        long price=RouteCost(route,LunarEconomy.ConstructionRate(LunarEconomy.CorridorPerMeter));
        feedback.text = $"Левый клик — построить переход за {Cash(price)} · Esc — отмена";
        if (!click || !CanPay(price)) return;

        ClearRoutePreview();
        InstallCorridor(selection, corridorFirst.Building, target.Building, corridorFirst.Port, target.Port, route).PaidCost=price;
        RecordMoney(selection.title,LunarEconomy.Category.Construction,-price);
        PressureNetwork.Rebuild(corridors, terrain, networkEdges);
        EnsureHangarCables();
        RefreshCableCrossings();
        RefreshPower();
        Cancel();
    }

    IEnumerator FindRoute(PressureRoute.Anchor target,Transform key)
    {
        yield return null; // Let hover and cancellation settle before doing any search work.
        string reason = PressureRoute.Failure;
        yield return PressureRoute.Plan(terrain, corridorFirst, target, placed, corridors, result =>
        {
            routeCache[key] = (result, reason);
            proposedRoute = result;
            routeFailure = reason;
            routePreviewDirty = true;
        }, message => reason = message);
        pendingRoute=null;
    }

    void StopRouteSearch()
    {
        if(pendingRoute==null) return;
        StopCoroutine(pendingRoute);
        pendingRoute=null;
    }

    BuildingInstance InstallCorridor(BuildingDefinition definition, BuildingInstance first, BuildingInstance second,
        Transform start, Transform end, Vector3[] route)
    {
        GameObject instance = Instantiate(definition.prefab, route[0], Quaternion.identity, transform);
        instance.name = definition.title;
        var corridor = instance.GetComponent<PressureCorridor>();
        corridor.Connect(first, second, route, start, end);
        var state = instance.AddComponent<BuildingInstance>();
        state.Initialize(definition, BuildingStatus.Built);
        corridors.Add(corridor);
        placed.Add(state);
        SetPortOccupied(start, true);
        SetPortOccupied(end, true);
        return state;
    }

    void InsertDockingNode(BuildingInstance node, DockingInsertion plan)
    {
        PressureCorridor original = plan.Original;
        BuildingInstance old = original.GetComponent<BuildingInstance>();
        IReadOnlyList<Transform> ports = node.GetComponent<LunarBaseModule>().ConnectionPorts;
        var before=InstallCorridor(old.Definition, original.First, node, original.StartPort, ports[2], plan.Before);
        var after=InstallCorridor(old.Definition, node, original.Second, ports[0], original.EndPort, plan.After);
        long firstLength=RouteCost(plan.Before,1000), secondLength=RouteCost(plan.After,1000);
        before.PaidCost=firstLength+secondLength>0?old.PaidCost*firstLength/(firstLength+secondLength):0;
        after.PaidCost=old.PaidCost-before.PaidCost;
        corridors.Remove(original);
        placed.Remove(old);
        original.gameObject.SetActive(false);
        Destroy(original.gameObject);
        PressureNetwork.Rebuild(corridors, terrain, networkEdges);
    }

    void ShowPortMarkers()
    {
        foreach (BuildingInstance building in placed)
        {
            if (building == null || !building.TryGetComponent(out LunarBaseModule module)) continue;
            foreach (Transform port in module.ConnectionPorts)
            {
                if (port == null || occupiedPorts.Contains(port)) continue;
                var markerRect = Rect("Free pressure port", hudCanvas.transform, new Vector2(.5f, .5f),
                    new Vector2(.5f, .5f), Vector2.zero, new Vector2(13f, 13f));
                markerRect.localRotation = Quaternion.Euler(0f, 0f, 45f);
                var marker = Fill(markerRect, Accent);
                marker.raycastTarget = false;
                portMarkers.Add(port, (building, marker));
            }
        }
    }

    PressureRoute.Anchor PickPort(Vector2 pointer)
    {
        var canvasRect = (RectTransform)hudCanvas.transform;
        PressureRoute.Anchor selected = default;
        float nearest = 17f * 17f;
        foreach (var entry in portMarkers)
        {
            Vector3 screen = mapCamera.WorldToScreenPoint(entry.Key.position + Vector3.up * .48f);
            bool visible = screen.z > 0f && mapCamera.pixelRect.Contains(screen);
            if(entry.Value.marker.gameObject.activeSelf!=visible) entry.Value.marker.gameObject.SetActive(visible);
            if (!visible) continue;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, screen, null, out Vector2 position);
            if(entry.Value.marker.rectTransform.anchoredPosition!=position)
                entry.Value.marker.rectTransform.anchoredPosition=position;
            bool firstPort = entry.Key == corridorFirst.Port;
            entry.Value.marker.color = firstPort ? new Color(.99f, .70f, .30f) : Accent;
            float distance = (pointer - (Vector2)screen).sqrMagnitude;
            if (distance >= nearest || firstPort) continue;
            nearest = distance;
            selected = new PressureRoute.Anchor(entry.Value.building, entry.Key);
        }
        return selected;
    }

    void ShowRoutePreview(Vector3[] route, bool valid)
    {
        ClearRoutePreview();
        Color color = valid ? Valid : Invalid;
        color.a = .32f;
        tint.SetColor("_Tint", color);
        PressureCorridor ghost = CopyCorridor(route, corridorFirst.Port, routeTarget.Port, tint);
        if (!valid)
        {
            ghost.BeginGeometry();
            ghost.AddSpan(route[0], route[1], null, true, true);
            ghost.FinishGeometry();
            return;
        }

        PressureNetwork.Rebuild(previewCorridors, terrain, new List<PressureNetwork.Edge>());

        PressureCorridor CopyCorridor(IReadOnlyList<Vector3> path, Transform first, Transform last, Material material)
        {
            var copy = Instantiate(selection.prefab, path[0], Quaternion.identity, transform)
                .GetComponent<PressureCorridor>();
            copy.name = "Предварительный переход";
            copy.VisualOnly = true;
            copy.PreviewMaterial = material;
            var points = new Vector3[path.Count];
            for (int i = 0; i < path.Count; i++) points[i] = path[i];
            copy.Connect(null, null, points, first, last);
            previewCorridors.Add(copy);
            return copy;
        }
    }

    void ClearRoutePreview()
    {
        foreach (PressureCorridor corridor in previewCorridors)
        {
            corridor.gameObject.SetActive(false);
            Destroy(corridor.gameObject);
        }
        previewCorridors.Clear();
    }

    void SetPortOccupied(Transform port, bool used)
    {
        if (port == null) return;
        if (used) occupiedPorts.Add(port);
        else occupiedPorts.Remove(port);
        if (portCaps.TryGetValue(port, out GameObject cap)) cap.SetActive(!used);
    }

    void RemoveInspectedBuilding()
    {
        if(operations!=null && expeditionSelection.Active &&
            expeditionSelection.Kind is ExpeditionObject.Rocket or ExpeditionObject.Wreck)
        {
            bool wreck=expeditionSelection.Kind==ExpeditionObject.Wreck;
            if(!wreck && !operations.IsParkedExpedition(expeditionSelection.Root)) return;
            if(!removalPending)
            {
                removalPending=true;
                if(wreck) removeBuildingLabel.text="Подтвердить удаление";
                else RefreshRocketRemoval();
                return;
            }
            if(wreck) operations.RemoveWreck(expeditionSelection.Root);
            else operations.RemoveParkedExpedition(expeditionSelection.Root);
            CloseInspection();
            return;
        }
        if (inspectedBuilding == null && inspectedPipe == null) return;
        if (!removalPending)
        {
            removalPending = true;
            long paid=inspectedBuilding!=null?inspectedBuilding.PaidCost:inspectedPipe.PaidCost;
            string name=inspectedBuilding!=null?inspectedBuilding.Definition.title:inspectedPipe.Visual.name;
            long refund=RefundForRemoval(inspectedBuilding,inspectedPipe);
            string quote=$"{name} · оплачено {Cash(paid)} · возврат {Cash(refund)}";
            if(actionsHint!=null) actionsHint.text=quote;
            Notify(NoticeKind.Information,quote);
            removeBuildingLabel.text = "Подтвердить удаление";
            return;
        }
        var building = inspectedBuilding;
        var pipe = inspectedPipe;
        long salvage=RefundForRemoval(building,pipe);
        string title=building!=null?building.Definition.title:pipe.Visual.name;
        CloseInspection();
        if (pipe != null) DeletePipe(pipe);
        if(building!=null) RemoveStructure(building);
        RecordMoney("Снос · "+title,LunarEconomy.Category.Salvage,salvage);
        UpdateAfterStructureRemoval();
    }

    long RefundForRemoval(BuildingInstance building,ColonyIndustry.Pipe pipe)
    {
        if(building==null) return LunarEconomy.Refund(pipe?.PaidCost??0);
        long refund=LunarEconomy.Refund(building.PaidCost);
        foreach(var corridor in corridors)
            if(corridor!=null && corridor.gameObject!=building.gameObject &&
                (corridor.First==building || corridor.Second==building) && corridor.TryGetComponent(out BuildingInstance link))
                refund+=LunarEconomy.Refund(link.PaidCost);
        foreach(var link in industry.Pipes)
            if(link.Source==building || link.Target==building) refund+=LunarEconomy.Refund(link.PaidCost);
        foreach(var cable in powerCables)
            if(cable.Value!=null && (cable.Key==building || cable.Value.Command==building))
                refund+=LunarEconomy.Refund(cable.Value.PaidCost);
        foreach(var cable in solarPeers)
            if(cable.Value!=null && (cable.Key.a==building || cable.Key.b==building))
                refund+=LunarEconomy.Refund(cable.Value.PaidCost);
        return refund;
    }

    void DestroyCollisionArea(Vector3 center)
    {
        CloseInspection();
        DestroyCommercialLaunches(center);
        foreach(var building in new List<BuildingInstance>(placed))
        {
            if(building==null || !placed.Contains(building)) continue;
            bool hit=LandingHazard.Overlaps(center,landingHazardRadius,building.transform.position,
                building.Definition.footprintRadius);
            if(building.TryGetComponent(out PressureCorridor corridor))
                hit=corridor.Occupies(center,landingHazardRadius);
            if(hit) RemoveStructure(building);
        }
        UpdateAfterStructureRemoval();
    }

    void RemoveStructure(BuildingInstance building)
    {
        operations?.PreserveLandingDuringPadRemoval(building);
        for (int i = corridors.Count - 1; i >= 0; i--)
        {
            PressureCorridor corridor = corridors[i];
            if (corridor.gameObject != building.gameObject && corridor.First != building && corridor.Second != building) continue;
            SetPortOccupied(corridor.StartPort, false);
            SetPortOccupied(corridor.EndPort, false);
            corridors.RemoveAt(i);
            placed.Remove(corridor.GetComponent<BuildingInstance>());
            corridor.gameObject.SetActive(false);
            Destroy(corridor.gameObject);
        }
        if (building.TryGetComponent(out LunarBaseModule module))
            foreach (Transform port in module.ConnectionPorts)
            {
                occupiedPorts.Remove(port);
                portCaps.Remove(port);
            }
        for (int i = industry.Pipes.Count - 1; i >= 0; i--)
            if (industry.Pipes[i].Source == building || industry.Pipes[i].Target == building)
                DeletePipe(industry.Pipes[i]);
        industry.Forget(building);
        var detached = new List<BuildingInstance>();
        foreach (var pair in powerCables)
            if (pair.Key == building || pair.Value == null || pair.Value.Command == building)
            {
                if (pair.Value != null)
                {
                    pair.Value.gameObject.SetActive(false);
                    Destroy(pair.Value.gameObject);
                }
                detached.Add(pair.Key);
            }
        foreach (BuildingInstance key in detached) powerCables.Remove(key);
        var peerKeys=new List<(BuildingInstance a,BuildingInstance b)>();
        foreach(var peer in solarPeers)
            if(peer.Key.a==building || peer.Key.b==building)
            {
                if(peer.Value!=null)
                {
                    peer.Value.gameObject.SetActive(false);
                    Destroy(peer.Value.gameObject);
                }
                peerKeys.Add(peer.Key);
            }
        foreach(var key in peerKeys) solarPeers.Remove(key);
        RefreshCableQuote();
        irradiance.Remove(building);
        disabledSolar.Remove(building);
        placed.Remove(building);
        inspectionImages.Remove(building);
        building.gameObject.SetActive(false);
        Destroy(building.gameObject);
    }

    void UpdateAfterStructureRemoval()
    {
        PressureNetwork.Rebuild(corridors,terrain,networkEdges);
        QueueSolarWiring();
        EnsureHangarCables();
        RefreshCableCrossings();
        RefreshPower();
        ApplyPowerBalance();
        TickColony(0f);
        RefreshButtons();
    }

    void DeletePipe(ColonyIndustry.Pipe pipe)
    {
        industry.Remove(pipe);
        if(pipe.Visual==null) return;
        pipe.Visual.SetActive(false);
        Destroy(pipe.Visual);
    }

    static bool HasPhysicalDock(BuildingKind kind) => kind == BuildingKind.DockingNode ||
        kind == BuildingKind.AirlockCapsule || kind == BuildingKind.ScienceLab ||
        kind == BuildingKind.Refinery || kind == BuildingKind.FuelWorks || kind==BuildingKind.FuelStorage;

    void AddPortCaps(BuildingInstance building)
    {
        if (!building.TryGetComponent(out LunarBaseModule module)) return;
        foreach (Transform port in module.ConnectionPorts)
        {
            if (port == null) continue;
            GameObject cap = CreatePortCap(port, building.GetComponent<MeshRenderer>().sharedMaterials[1],
                HasPhysicalDock(building.Kind));
            portCaps.Add(port, cap);
        }
    }

    static GameObject CreatePortCap(Transform port, Material material, bool collidable)
    {
        var cap = GameObject.CreatePrimitive(PrimitiveType.Cube);
        cap.name = "Sealed docking panel";
        if (!collidable)
        {
            cap.GetComponent<Collider>().enabled = false;
            Destroy(cap.GetComponent<Collider>());
        }
        cap.transform.SetParent(port, false);
        cap.transform.localPosition = new Vector3(0f, (PressureCorridor.Roof + PressureCorridor.Floor) * .5f, -.02f);
        cap.transform.localScale = new Vector3(PressureCorridor.HalfWidth * 2f,
            PressureCorridor.Roof - PressureCorridor.Floor, .09f);
        cap.GetComponent<Renderer>().sharedMaterial = material;
        return cap;
    }

    static void AddDisplayCaps(GameObject model)
    {
        Material material = model.GetComponent<MeshRenderer>().sharedMaterials[1];
        foreach (Transform port in model.GetComponent<LunarBaseModule>().ConnectionPorts)
            if (port != null) CreatePortCap(port, material, false);
    }

    Transform pendingWorkerInspection;

    void TryInspectBuilding()
    {
        Vector3 pointer = Input.mousePosition;
        if (!mapCamera.pixelRect.Contains(pointer) || IsOverInterface(pointer)) return;
        Ray ray = mapCamera.ScreenPointToRay(pointer);
        bool hasHit = Physics.Raycast(ray, out RaycastHit hit, mapCamera.farClipPlane,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        if(TryInspectShuttle(ray,hasHit?hit.distance:mapCamera.farClipPlane)) return;
        BuildingInstance building = hasHit ? hit.collider.GetComponentInParent<BuildingInstance>() : null;
        var actor = operations != null
            ? operations.Pick(ray,hasHit?hit.distance:mapCamera.farClipPlane,building)
            : default;
        if(!actor.Active && operations!=null && operations.TryPickCargo(ray,hasHit?hit.distance:mapCamera.farClipPlane,out var cargo))
        {
            InspectDeliveredCargo(cargo);
            return;
        }
        if (!actor.Active && Physics.Raycast(ray, out RaycastHit pipeHit, hasHit ? hit.distance : mapCamera.farClipPlane,
            1 << 2, QueryTriggerInteraction.Collide))
        {
            foreach (var pipe in industry.Pipes)
                if (pipe.Visual!=null && pipe.Source!=null && pipe.Target!=null &&
                    pipeHit.collider.transform.IsChildOf(pipe.Visual.transform))
                {
                    InspectPipe(pipe);
                    return;
                }
        }
        if(actor.Active)
        {
            var interior=operations.WorkerInterior(actor);
            if(interior==null || pendingWorkerInspection==actor.Root && inspectedBuilding==interior ||
                expeditionSelection.Root==actor.Root)
            {
                pendingWorkerInspection=null;
                InspectExpedition(actor);
                return;
            }
            InspectBuilding(interior);
            pendingWorkerInspection=actor.Root;
            return;
        }
        pendingWorkerInspection=null;
        InspectBuilding(building);
    }

    void InspectBuilding(BuildingInstance building)
    {
        if (building == null || building.Status != BuildingStatus.Built)
        {
            CloseInspection();
            return;
        }
        if (building == inspectedBuilding) return;
        CloseInspection();
        SetBuildingActions(building);
        ClearRemovalSelection();
        inspectedBuilding = building;
        SetHazardVisible(building.Kind == BuildingKind.LandingPad,false);
        SetCatalogOpen(false);
        BuildingDefinition definition = building.Definition;
        inspectionTitle.text = definition.title?.Trim() ?? string.Empty;
        RefreshInspectionPower();
        inspectionCharacteristics.text = building.TryGetComponent(out PressureCorridor corridor)
            ? "Подключения:\n• " + (corridor.First != null ? corridor.First.Definition.title : "Узел сети переходов") +
                "\n• " + (corridor.Second != null ? corridor.Second.Definition.title : "Узел сети переходов")
            : CatalogText(definition.characteristics);
        removeBuildingButton.gameObject.SetActive(false);
        RefreshInspectionThumbnail();
        if (!inspectionImages.ContainsKey(building) && building.TryGetComponent<LunarLandingPad>(out _))
            StartCoroutine(RenderThumbnail(definition, shot =>
            {
                if (building == null || !placed.Contains(building)) return;
                inspectionImages[building] = shot;
                if (inspectedBuilding == building) RefreshInspectionThumbnail();
            }, building));

        Vector3[] perimeter = GetPerimeter(definition);
        if (building.TryGetComponent(out LunarLandingPad pad))
        {
            Vector2 toes = pad.RampToeHeights;
            perimeter[0].y = toes.x + .16f;
            perimeter[1].y = toes.y + .16f;
        }
        inspectionOutline.transform.SetPositionAndRotation(building.transform.position, building.transform.rotation);
        inspectionOutline.positionCount = perimeter.Length;
        inspectionOutline.SetPositions(perimeter);
        if (corridor != null)
        {
            inspectionOutline.positionCount = corridor.Route.Count;
            inspectionOutline.loop = false;
            for (int i = 0; i < corridor.Route.Count; i++)
                inspectionOutline.SetPosition(i, corridor.Route[i] - building.transform.position + Vector3.up * 1.55f);
        }
        else inspectionOutline.loop = true;
        inspectionOutline.gameObject.SetActive(true);
        inspectionPanel.gameObject.SetActive(true);
        RefreshBuildingActions();
        UpdateInspectionScale();
        ResetInspectionScroll();
    }

    void ResetInspectionScroll()
    {
        LayoutRebuilder.ForceRebuildLayoutImmediate(inspectionScroll.content);
        inspectionScroll.StopMovement();
        inspectionScroll.content.anchoredPosition=Vector2.zero;
        inspectionScroll.verticalNormalizedPosition=1f;
    }

    void RefreshInspectionThumbnail()
    {
        if (inspectedBuilding == null) return;
        BuildingDefinition definition = inspectedBuilding.Definition;
        if (!inspectionImages.TryGetValue(inspectedBuilding, out Texture image) &&
            !catalogRenders.TryGetValue(definition, out image))
            image = definition.thumbnail;
        inspectionImage.enabled = true;
        ShowThumbnail(inspectionImage, image);
    }

    void CloseInspection()
    {
        pendingWorkerInspection=null;
        CloseSubjectProfile();
        if(shortagePanel!=null) shortagePanel.gameObject.SetActive(false);
        expeditionSelection=default;
        inspectedCargo=null;
        SetHazardVisible(false);
        ClearRemovalSelection();
        inspectedBuilding = null;
        SetBuildingActions(null);
        inspectionPanel.gameObject.SetActive(false);
        inspectionOutline.gameObject.SetActive(false);
    }

    bool CanPlace(BuildingDefinition definition, Vector3 hit, out Vector3 origin, out string reason,
        PressureCorridor replacedCorridor = null)
    {
        float radius = definition.footprintRadius;
        Rect ramp = Extension(definition);
        bool airport=definition.kind==BuildingKind.LunarAirport;
        if (!TerrainFoundation.Evaluate(terrain, definition, hit, placementFacing, ramp, out origin, out reason))
            return false;
        if(airport) ramp=ShuttleConfiguration.AirportFootprint;

        if(operations!=null && operations.OccupiesExpeditionSite(origin,radius))
        {
            reason=operations.OccupiesWreck(origin,radius)?"Площадка занята обломками ракеты":"Площадка занята ракетой";
            return false;
        }
        foreach (BuildingInstance item in placed)
        {
            if (item == null) continue;
            Vector3 delta = item.transform.position - origin;
            if (item.TryGetComponent(out PressureCorridor passage))
            {
                if (passage == replacedCorridor) continue;
                if ((airport || !passage.Occupies(origin, radius + 3.6f)) &&
                    !RampCrossesCorridor(ramp, origin, passage)) continue;
            }
            else if (!Overlap(definition, placementFacing, item.Definition, item.transform.rotation, delta)) continue;
            reason = "Площадка пересекается с другим сооружением";
            return false;
        }
        if (replacedCorridor == null)
        {
            if (OverCable(powerCables.Values,origin) || OverCable(solarPeers.Values,origin))
            {
                reason = "Площадка пересекает электрический кабель";
                return false;
            }
            foreach (var pipe in industry.Pipes)
            {
                if (pipe.Visual == null) continue;
                foreach (Vector3 sample in pipe.Path)
                {
                    Vector3 delta = sample - origin;
                    if(airport)
                    {
                        delta=Quaternion.Inverse(placementFacing)*delta;
                        if(!ramp.Contains(new Vector2(delta.x,delta.z))) continue;
                    }
                    else if (delta.x * delta.x + delta.z * delta.z >= radius * radius) continue;
                    reason = "Площадка пересекает промышленный трубопровод";
                    return false;
                }
            }
        }
        reason = string.Empty;
        return true;

        bool OverCable(IEnumerable<SolarPowerCable> cables, Vector3 where)
        {
            foreach (SolarPowerCable cable in cables)
                if (cable != null && (!airport && cable.Crosses(where,radius) || RampCrossesCable(ramp,where,cable))) return true;
            return false;
        }

    }

    readonly ColonyPowerNetwork.Topology powerTopology=new();

    void RefreshPower()
    {
        powerTopology.Dirty=true;
        gridDirty=true;
    }

    const string MissingCommandText="Здание не работает: отсутствует командный пункт";
    const string MissingCommandWarning="<color=#FF7070>"+MissingCommandText+"</color>";
    bool commandNoticeSent;

    bool BuildingMissingCommand(BuildingInstance site) =>
        site!=null && ColonyPowerNetwork.NeedsCommand(site.Kind) && CommandPost()==null;

    void NotifyMissingCommand()
    {
        if(commandNoticeSent) return;
        commandNoticeSent=true;
        ArchiveNotice(NoticeKind.Warning,"Для полноценной работы базы необходимо построить командный пункт",
            category:JournalCategory.Guidance);
    }

    void ApplyPowerBalance()
    {
        var command=CommandPost();
        if(command==null && !commandNoticeSent)
            foreach(var building in placed)
                if(building!=null && ColonyPowerNetwork.NeedsCommand(building.Kind))
                {
                    NotifyMissingCommand();
                    break;
                }
        var balance=ColonyPowerNetwork.Recalculate(command,placed,networkEdges,powerCables,
            LiveSolarPeers(),CachedSunlight,disabledSolar,powerTopology);
        UpdatePowerSnapshot(balance);
        SyncGridWarnings(balance);
        industry.SyncPower();
        RefreshInspectionPower();
        RefreshBuildingActions();
    }

    void RefreshInspectionPower()
    {
        if (inspectedBuilding == null) return;
        if(inspectedBuilding.Kind==BuildingKind.UnitedStatesFlag)
        {
            inspectionDescription.text=inspectedBuilding.Definition.inspectionDescription;
            inspectionPower.text="Флаг установлен";
            inspectionStock.text="";
            inspectionStock.gameObject.SetActive(false);
            return;
        }
        string description = CatalogText(inspectedBuilding.Definition.inspectionDescription);
        string stock = industry.Stock(inspectedBuilding);
        bool missingCommand=BuildingMissingCommand(inspectedBuilding);
        string block=StructureBlock(inspectedBuilding);
        string details=missingCommand?MissingCommandWarning:PowerStatusText(inspectedBuilding);
        if(!missingCommand && !string.IsNullOrEmpty(block)) details+="\n<color=#FF7070>"+block+"</color>";
        if(inspectedBuilding.Kind==BuildingKind.LandingPad) details+=" · автономное питание";
        inspectionDescription.text=description;
        string generation=inspectedBuilding.Kind==BuildingKind.SolarStation?
            $"Выработка электроэнергии: {(missingCommand || disabledSolar.Contains(inspectedBuilding)?0f:inspectedBuilding.Definition.solarCapacityKw*CachedSunlight(inspectedBuilding)):F1} кВт\n":"";
        string consumption=inspectedBuilding.RequiredKw>0?
            $"Потребление электроэнергии: {inspectedBuilding.RequiredKw:0.##} кВт\nПолучает: {inspectedBuilding.ReceivedKw:0.##} кВт\n":"";
        inspectionPower.text=generation+consumption+details;
        inspectionPower.text+=BuildingWorkDetail(inspectedBuilding);
        inspectionStock.text=stock;
        inspectionStock.gameObject.SetActive(stock.Length>0);

    }

    void ToggleSurfaceDoor()
    {
        if (inspectedBuilding != null && inspectedBuilding.TryGetComponent(out LunarBaseModule capsule))
            capsule.ToggleSurfaceDoor();
        RefreshInspectionPower();
    }

    void ToggleSolarPower()
    {
        if (inspectedBuilding == null || inspectedBuilding.Kind != BuildingKind.SolarStation) return;
        if (!disabledSolar.Remove(inspectedBuilding)) disabledSolar.Add(inspectedBuilding);
        gridDirty=true;
    }

    BuildingInstance LandingPad()
    {
        foreach (BuildingInstance building in placed)
            if (building != null && building.Kind == BuildingKind.LandingPad) return building;
        return null;
    }

    void RefreshCableCrossings()
    {
        crossingDirty = true;
        RefreshPower();
    }

    System.Collections.IEnumerator RefitConnections()
    {
        if (powerCables.Count == 0 && solarPeers.Count == 0 && industry.Pipes.Count == 0) yield break;
        var spans = new List<(Vector3 from, Vector3 to)>();
        foreach (PressureCorridor corridor in corridors)
        {
            if (corridor == null) continue;
            var sections = corridor.Centerline;
            for (int i = 1; i < sections.Count; i++)
                spans.Add((sections[i-1].point, sections[i].point));
        }
        var modules = new List<(Vector3 center, float radius)>();
        foreach (BuildingInstance building in placed)
            if (building != null && building.Kind == BuildingKind.DockingNode)
                modules.Add((building.transform.position, building.Definition.footprintRadius));
        var hangarFeederObstacles=new List<(Vector3 center,float radius)>();
        foreach(var building in placed)
            if(building!=null && building.Kind is not (BuildingKind.PressureCorridor or BuildingKind.UnitedStatesFlag))
                hangarFeederObstacles.Add((building.transform.position,building.Definition.footprintRadius));
        var cables = new List<SolarPowerCable>(powerCables.Values);
        cables.AddRange(solarPeers.Values);
        var links = new List<ColonyIndustry.Pipe>(industry.Pipes);
        foreach (SolarPowerCable cable in cables)
        {
            if (cable == null || !cable.isActiveAndEnabled) continue;
            var owner=cable.GetComponentInParent<BuildingInstance>();
            cable.UpdateCrossings(terrain,spans,owner!=null && owner.Kind==BuildingKind.CargoHangar?
                hangarFeederObstacles:modules);
            yield return null;
        }
        foreach (var pipe in links)
        {
            if (pipe.Visual == null || !pipe.Visual.activeInHierarchy) continue;
            FitIndustryLink(pipe, spans, modules);
            yield return null;
        }
    }

    void EnsureHangarCables() => hangarWiringDirty = true;

    System.Collections.IEnumerator WireHangars()
    {
        BuildingInstance command = CommandPost();
        if (command == null) yield break;
        var candidates = new List<BuildingInstance>(placed);
        foreach (BuildingInstance hangar in candidates)
        {
            if (command == null || !command.isActiveAndEnabled) yield break;
            if (hangar == null || !hangar.isActiveAndEnabled || hangar.Kind != BuildingKind.CargoHangar ||
                (powerCables.TryGetValue(hangar,out SolarPowerCable existing) && existing != null)) continue;
            Vector3[] route=SolarPowerCable.PlanHangarFeed(terrain,hangar,command);
            if(route.Length<2) continue;
            QuoteCable(hangar,command,route);
            yield return null;
        }
    }

    void SetHazardVisible(bool visible,bool warning = true,Vector3? previewCenter = null)
    {
        if (visible)
        {
            BuildingInstance pad = LandingPad();
            if (pad == null && !previewCenter.HasValue) visible = false;
            else
            {
                Vector3 center = previewCenter ?? pad.transform.position;
                if (landingHazardMaterial == null)
                {
                    landingHazardMaterial = new Material(previewMaterial);
                    landingHazardMaterial.SetColor("_Tint",new Color(.99f,.45f,.11f,.83f));
                }
                if (landingHazard == null)
                {
                    landingHazard=LandingHazard.Create(transform,terrain,center,landingHazardRadius,landingHazardMaterial);
                    hazardCenter=center;
                }
                else if ((center-hazardCenter).sqrMagnitude > .81f)
                {
                    landingHazard.Fit(terrain,center,landingHazardRadius);
                    hazardCenter=center;
                }
            }
        }
        if (landingHazard != null) landingHazard.gameObject.SetActive(visible);
        if(landingHint!=null) landingHint.gameObject.SetActive(visible && warning);
    }

    BuildingInstance CommandPost()
    {
        foreach (BuildingInstance building in placed)
            if (building != null && building.isActiveAndEnabled && building.Definition.kind == BuildingKind.CommandPost) return building;
        return null;
    }

    LineRenderer prospectiveSolarRing;
    Vector3 prospectiveSolarCenter;

    void ShowSolarZone()
    {
        if (solarZoneMaterial == null)
        {
            solarZoneMaterial = new Material(previewMaterial);
            solarZoneMaterial.SetColor("_Tint",new Color(.35f,.81f,.55f,.63f));
        }
        foreach (BuildingInstance item in placed)
        {
            if (item == null || (item.Kind != BuildingKind.CommandPost && item.Kind != BuildingKind.SolarStation)) continue;
            var ring=CreateOutline("Solar connection radius",transform,solarZoneMaterial);
            PlaceRing(ring,item.transform.position,solarConnectionRadius,110,.35f);
            coverageRings.Add(ring);
        }
        prospectiveSolarRing = CreateOutline("Proposed solar connection radius", transform, solarZoneMaterial);
        prospectiveSolarRing.gameObject.SetActive(false);
        coverageRings.Add(prospectiveSolarRing);
    }

    bool RampCrossesCable(Rect ramp, Vector3 origin, SolarPowerCable cable)
    {
        if (ramp.width <= 0f) return false;
        for (float distance = ramp.yMin; distance <= ramp.yMax + .03f; distance += .60f)
        {
            Vector3 point = origin + placementFacing * new Vector3(0f, 0f, Mathf.Min(distance, ramp.yMax));
            if (cable.Crosses(point, ramp.width * .5f + .15f)) return true;
        }
        return false;
    }

    bool RampCrossesCorridor(Rect ramp, Vector3 origin, PressureCorridor passage)
    {
        if (ramp.width <= 0f) return false;
        for (float z = ramp.yMin; z <= ramp.yMax + .01f; z += 1f)
        {
            Vector3 point = origin + placementFacing * new Vector3(0f, 0f, Mathf.Min(z, ramp.yMax));
            if (passage.Occupies(point, ramp.width * .5f + 1.65f)) return true;
        }
        return false;
    }

    static Rect Extension(BuildingDefinition definition) =>
        definition.kind == BuildingKind.LandingPad ? LunarLandingPad.RampFootprint :
        definition.kind == BuildingKind.CargoHangar ? CargoHangarRamp.Footprint : default;

    static bool Overlap(BuildingDefinition first, Quaternion firstFacing, BuildingDefinition second,
        Quaternion secondFacing, Vector3 offset)
    {
        offset.y = 0f;
        float combined = first.footprintRadius + second.footprintRadius;
        bool airportFirst=first.kind==BuildingKind.LunarAirport, airportSecond=second.kind==BuildingKind.LunarAirport;
        if (!airportFirst && !airportSecond && offset.sqrMagnitude < combined * combined) return true;
        Rect a = airportFirst?ShuttleConfiguration.AirportFootprint:Extension(first);
        Rect b = airportSecond?ShuttleConfiguration.AirportFootprint:Extension(second);
        if ((!airportSecond && DiskIntersects(a, Quaternion.Inverse(firstFacing) * offset, second.footprintRadius)) ||
            (!airportFirst && DiskIntersects(b, Quaternion.Inverse(secondFacing) * -offset, first.footprintRadius))) return true;
        if (a.width <= 0f || b.width <= 0f) return false;

        Vector3 ax = firstFacing * Vector3.right, az = firstFacing * Vector3.forward;
        Vector3 bx = secondFacing * Vector3.right, bz = secondFacing * Vector3.forward;
        Vector3 between = offset + b.center.x * bx + b.center.y * bz - a.center.x * ax - a.center.y * az;
        return !Separates(ax) && !Separates(az) && !Separates(bx) && !Separates(bz);

        bool Separates(Vector3 axis)
        {
            float span = (Mathf.Abs(Vector3.Dot(ax, axis)) * a.width + Mathf.Abs(Vector3.Dot(az, axis)) * a.height +
                Mathf.Abs(Vector3.Dot(bx, axis)) * b.width + Mathf.Abs(Vector3.Dot(bz, axis)) * b.height) * .5f;
            return Mathf.Abs(Vector3.Dot(between, axis)) >= span;
        }

        static bool DiskIntersects(Rect rect, Vector3 center, float radius)
        {
            if (rect.width <= 0f) return false;
            var nearest = new Vector2(Mathf.Clamp(center.x, rect.xMin, rect.xMax),
                Mathf.Clamp(center.z, rect.yMin, rect.yMax));
            return (nearest - new Vector2(center.x, center.z)).sqrMagnitude < radius * radius;
        }
    }

    bool IsOverInterface(Vector2 pointer)
    {
        if (EventSystem.current == null) return false;
        uiHits.Clear();
        raycaster.Raycast(new PointerEventData(EventSystem.current) { position = pointer }, uiHits);
        return uiHits.Count != 0;
    }

    const string ConstructionCrewWarning="Для строительства необходимо присутствие работников на Луне";

    bool HasLivingConstructionCrew() =>
        System.Array.Exists(personnel.Members,member=>member.Arrival>=0 && !member.Lost);

    bool RequireConstructionCrew()
    {
        if(HasLivingConstructionCrew()) return true;
        Notify(NoticeKind.Warning,ConstructionCrewWarning);
        return false;
    }

    void Select(BuildingDefinition definition)
    {
        if(definition.kind!=BuildingKind.PressureCorridor && !CanPay(LunarEconomy.ConstructionPrice(definition.kind))) return;
        if(!RequireConstructionCrew()) return;
        if (!Available(definition))
        {
            Notify(NoticeKind.Warning,"Достигнут лимит сооружений этого типа");
            return;
        }
        Cancel();
        CloseInspection();
        selection = definition;
        selectionFrame = Time.frameCount;
        SetCatalogOpen(false);
        if (definition.kind == BuildingKind.PressureCorridor)
        {
            ShowPortMarkers();
            feedback.transform.parent.gameObject.SetActive(true);
            return;
        }
        if (definition.kind == BuildingKind.SolarStation) ShowSolarZone();
        Vector3 towardPlayer = definition.kind==BuildingKind.UnitedStatesFlag?mapCamera.transform.forward:-mapCamera.transform.forward;
        towardPlayer.y = 0f;
        defaultPlacementFacing = towardPlayer.sqrMagnitude > .001f ? Quaternion.LookRotation(towardPlayer) : Quaternion.identity;
        placementFacing = defaultPlacementFacing;
        preview = Instantiate(definition.prefab, transform.position, placementFacing, transform);
        preview.name = "Превью строительства";
        preview.AddComponent<BuildingInstance>().Initialize(definition, BuildingStatus.Preview);
        if (HasPhysicalDock(definition.kind)) AddDisplayCaps(preview);
        foreach (Collider collider in preview.GetComponentsInChildren<Collider>(true))
            collider.enabled = false;
        foreach (Light light in preview.GetComponentsInChildren<Light>())
            light.enabled = false;
        foreach (Renderer renderer in preview.GetComponentsInChildren<Renderer>(true))
        {
            Material[] materials = renderer.sharedMaterials;
            for (int i = 0; i < materials.Length; i++)
            {
                // The cabin glass already has its own transparent pass.
                if (materials[i].GetTag("RenderType", false) == "Transparent") continue;
                var ghost = new Material(materials[i]);
                Color color = ghost.GetColor("_BaseColor");
                color.a = .48f;
                ghost.SetColor("_BaseColor", color);
                ghost.SetFloat("_Surface", 1f);
                ghost.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                ghost.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                ghost.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
                ghost.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
                ghost.SetFloat("_ZWrite", 1f);
                ghost.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                ghost.SetOverrideTag("RenderType", "Transparent");
                ghost.renderQueue = (int)RenderQueue.Transparent;
                materials[i] = ghost;
                ghostMaterials.Add(ghost);
            }
            renderer.sharedMaterials = materials;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
        }
        if (definition.kind is not (BuildingKind.LandingPad or BuildingKind.UnitedStatesFlag))
        {
            previewFooting = TerrainFoundation.Add(preview, preview.GetComponent<MeshRenderer>().sharedMaterials[2]);
            lastFootingPosition = Vector3.one * float.PositiveInfinity;
        }
        previewOutline = CreateOutline("Placement perimeter", preview.transform, tint);
        Vector3[] perimeter = GetPerimeter(definition);
        previewOutline.positionCount = perimeter.Length;
        previewOutline.SetPositions(perimeter);
        preview.SetActive(false);
        feedback.transform.parent.gameObject.SetActive(true);
    }

    static Vector3[] GetPerimeter(BuildingDefinition definition)
    {
        if(definition.kind==BuildingKind.LunarAirport)
        {
            Rect area=ShuttleConfiguration.AirportFootprint;
            return new[]{new Vector3(area.xMin,.72f,area.yMin),new Vector3(area.xMin,.72f,area.yMax),
                new Vector3(area.xMax,.72f,area.yMax),new Vector3(area.xMax,.72f,area.yMin)};
        }
        Rect ramp = Extension(definition);
        const int samples = 64;
        var perimeter = new List<Vector3>(samples + 4);
        float angleCut = ramp.width > 0f ? Mathf.Asin(ramp.xMax / definition.footprintRadius) : 0f;
        if (ramp.width > 0f)
        {
            perimeter.Add(new Vector3(ramp.xMin, .72f, ramp.yMax));
            perimeter.Add(new Vector3(ramp.xMax, .72f, ramp.yMax));
        }
        for (int i = 0; i <= samples; i++)
        {
            float angle = Mathf.Lerp(angleCut, Mathf.PI * 2f - angleCut, i / (float)samples);
            perimeter.Add(new Vector3(Mathf.Sin(angle) * definition.footprintRadius, .72f,
                Mathf.Cos(angle) * definition.footprintRadius));
        }
        return perimeter.ToArray();
    }

    static LineRenderer CreateOutline(string name, Transform parent, Material material)
    {
        var outline = new GameObject(name, typeof(LineRenderer));
        outline.transform.SetParent(parent, false);
        var line = outline.GetComponent<LineRenderer>();
        line.useWorldSpace = false;
        line.loop = true;
        line.widthMultiplier = .18f;
        line.sharedMaterial = material;
        line.shadowCastingMode = ShadowCastingMode.Off;
        return line;
    }

    void Cancel()
    {
        StopRouteSearch();
        routeCache.Clear();
        selection = null;
        corridorFirst = default;
        routeTarget = default;
        foreach (var entry in portMarkers.Values)
        {
            entry.marker.gameObject.SetActive(false);
            Destroy(entry.marker.gameObject);
        }
        portMarkers.Clear();
        proposedRoute = null;
        previewFooting = null;
        sampledPlacement = false;
        sampledCorridor = null;
        plannedInsertion = null;
        pipeMode=false;
        pipeStart=null;
        quotedPipeTarget=null;
        quotedPipePath=null;
        SetHazardVisible(false);
        foreach (LineRenderer ring in coverageRings)
        {
            ring.gameObject.SetActive(false);
            Destroy(ring.gameObject);
        }
        coverageRings.Clear();
        prospectiveSolarRing = null;
        ClearRoutePreview();
        routePreviewDirty = true;
        if (preview != null)
        {
            preview.SetActive(false);
            Destroy(preview);
            preview = null;
            previewOutline = null;
        }
        foreach (Material material in ghostMaterials) Destroy(material);
        ghostMaterials.Clear();
        feedback.transform.parent.gameObject.SetActive(false);
    }

    bool HasBuildRoom(BuildingDefinition definition)
    {
        if (definition.kind is BuildingKind.PressureCorridor or BuildingKind.DockingNode || definition.maximumCount == 0) return true;
        int count = 0;
        foreach (BuildingInstance item in placed)
            if (item != null && item.Definition == definition) count++;
        return count < definition.maximumCount;
    }

    bool Available(BuildingDefinition definition) => HasBuildRoom(definition);

    void RefreshButtons()
    {
        foreach (var entry in selectionButtons)
        {
            bool available=Available(entry.Key);
            entry.Value.button.interactable=true;
            long cost=LunarEconomy.ConstructionPrice(entry.Key.kind);
            bool affordable=flightBudget>=cost;
            entry.Value.status.text=!available?"Установлено":entry.Key.kind==BuildingKind.PressureCorridor?
                Cash(LunarEconomy.ConstructionRate(LunarEconomy.CorridorPerMeter))+"/м":affordable?Cash(cost):Cash(cost)+" · нет средств";
            entry.Value.status.color=affordable?Light:StatsRed;
        }
    }

    void CreateInterface()
    {
        if (EventSystem.current == null && FindFirstObjectByType<EventSystem>() == null)
        {
            var events = new GameObject("Construction events", typeof(EventSystem), typeof(StandaloneInputModule));
            events.transform.SetParent(transform, false);
        }

        var canvas = hudRoot = new GameObject("Construction HUD", typeof(RectTransform), typeof(Canvas),
            typeof(CanvasScaler), typeof(GraphicRaycaster));
        canvas.transform.SetParent(transform, false);
        hudCanvas = canvas.GetComponent<Canvas>();
        hudCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
        hudCanvas.sortingOrder = 20;
        var scaler = canvas.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1440f, 900f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
        scaler.referencePixelsPerUnit = 100f;
        raycaster = canvas.GetComponent<GraphicRaycaster>();

        RectTransform toggle = Rect("Open construction", canvas.transform, new Vector2(1f, 0f), new Vector2(1f, 0f),
            new Vector2(-30f, 28f), new Vector2(216f, 56f));
        Button toggleButton = MakeButton(toggle, UiMint, () =>
        {
            CloseInspection();
            SetCatalogOpen(!catalogOpen);
        });
        toggleButton.targetGraphic.color = UiMint;
        Round((Image)toggleButton.targetGraphic);
        var icon = Picture(Rect("Hammer", toggle, new Vector2(0f, .5f), new Vector2(0f, .5f),
            new Vector2(15f, 0f), new Vector2(28f, 28f)), hammerIcon);
        icon.color = Panel;
        Label(Rect("Title", toggle, new Vector2(0f, .5f), new Vector2(0f, .5f),
            new Vector2(51f, 0f), new Vector2(155f, 32f)), "Строительство", 20, Panel, FontStyles.Bold);

        CreateCatalog(canvas.transform);

        RectTransform help = Rect("Placement hint", canvas.transform, new Vector2(.5f, 0f), new Vector2(.5f, 0f),
            new Vector2(0f, 104f), new Vector2(555f, 41f));
        Fill(help, Panel);
        feedback = Label(Rect("Placement message", help, new Vector2(.5f, .5f), new Vector2(.5f, .5f),
            Vector2.zero, new Vector2(530f, 32f)), "", 16, Light);
        feedback.alignment = TextAlignmentOptions.Center;
        WrapText(feedback);
        feedback.enableAutoSizing = true;
        feedback.fontSizeMin = 12f;
        feedback.fontSizeMax = 16f;
        landingHint=Label(Rect("Landing site warning",canvas.transform,Bottom,Bottom,
            new Vector2(0f,156f),new Vector2(660f,37f)),LandingWarningText,14,NoticeYellow);
        landingHint.alignment=TextAlignmentOptions.Center;
        FitHudText(landingHint,11f,14f);
        landingHint.gameObject.SetActive(false);
        help.gameObject.SetActive(false);
        CreateInspectionPanel(canvas.transform);
        CreateColonyHud(canvas.transform);
        CreateLunarReadouts(canvas.transform);
        CreateColonyDashboard(canvas.transform);
        CreateSubjectProfile(canvas.transform);
        CreateTravel(canvas.transform);
        var dayBadge=Rect("Game day",canvas.transform,TopLeft,TopLeft,new Vector2(24f,-17f),new Vector2(125f,38f));
        var daySurface=Fill(dayBadge,HudSurface);
        Round(daySurface);
        daySurface.raycastTarget=false;
        globalDayReadout=Centered(dayBadge,"Сутки 1",17,Light);
        foreach(var notice in noticeRows) notice.Rect.SetAsLastSibling();
        CreateMessageHistory(canvas.transform);
        CreateBudget(canvas.transform);
        CreateReturnControls(canvas.transform);
        CreatePerformanceControls(dayBadge);
        CreateCountrySelection(canvas.transform);
    }

    void CreateInspectionPanel(Transform canvas)
    {
        Color cyan = new Color32(125, 202, 255, 255);
        inspectionTint = new Material(previewMaterial);
        inspectionTint.SetColor("_Tint", cyan);
        inspectionOutline = CreateOutline("Inspected building perimeter", transform, inspectionTint);
        inspectionOutline.widthMultiplier = .15f;

        const float viewportHeight = 432f;
        inspectionPanel = Rect("Building information", canvas, new Vector2(1f, 0f), new Vector2(1f, 0f),
            new Vector2(-30f, 100f), new Vector2(InspectionWidth, InspectionHeight));
        Fill(inspectionPanel, Panel);
        Vector2 leftTop = new Vector2(0f, 1f);
        Fill(Rect("Inspection accent", inspectionPanel, leftTop, leftTop,
            Vector2.zero, new Vector2(InspectionWidth, 3f)), cyan).raycastTarget = false;
        Button close = MakeButton(Rect("Close information", inspectionPanel, Vector2.one, Vector2.one,
            new Vector2(-10f, -12f), new Vector2(30f, 30f)), Card, CloseInspection);
        TextMeshProUGUI closeLabel = Label(Rect("Close label", close.transform, new Vector2(.5f, .5f),
            new Vector2(.5f, .5f), Vector2.zero, new Vector2(28f, 28f)), "×", 22, Light);
        closeLabel.alignment = TextAlignmentOptions.Center;

        RectTransform viewport = Rect("Information viewport", inspectionPanel, leftTop, leftTop,
            new Vector2(16f, -16f), new Vector2(368f, viewportHeight));
        Fill(viewport, Panel);
        viewport.gameObject.AddComponent<RectMask2D>();
        inspectionScroll = viewport.gameObject.AddComponent<ScrollRect>();
        inspectionScroll.viewport = viewport;
        inspectionScroll.horizontal = false;
        inspectionScroll.vertical = true;
        inspectionScroll.movementType = ScrollRect.MovementType.Clamped;
        inspectionScroll.scrollSensitivity = 27f;

        RectTransform content = Rect("Information flow", viewport, leftTop, leftTop, Vector2.zero, Vector2.zero);
        content.anchorMax = Vector2.one;
        inspectionScroll.content = content;
        AddVerticalFlow(content, 0, 12f);

        inspectionTitle = InspectionText("Building name", 24, Light, FontStyles.Bold);
        RectTransform frame = Rect("Image frame", content, leftTop, leftTop, Vector2.zero, Vector2.zero);
        frame.gameObject.AddComponent<LayoutElement>().preferredHeight = 184f;
        inspectionImage = Thumbnail(frame, null);
        inspectionDescription = InspectionText("Purpose", 17, Light);
        inspectionPower = InspectionText("Electricity", 16, Light);
        RectTransform divider = Rect("Characteristics divider", content, leftTop, leftTop, Vector2.zero, Vector2.zero);
        divider.gameObject.AddComponent<LayoutElement>().preferredHeight = 1f;
        Fill(divider, Card).raycastTarget = false;
        inspectionCharacteristics = InspectionText("Characteristics", 17, Muted);
        inspectionStock = InspectionText("Resources and operation", 16, Light);
        AddScrollbar(inspectionScroll, inspectionPanel, -56f, viewportHeight - 40f);
        RectTransform removeRow = Rect("Remove corridor row", content, leftTop, leftTop, Vector2.zero, Vector2.zero);
        removeRow.gameObject.AddComponent<LayoutElement>().preferredHeight = 36f;
        removeBuildingButton = MakeButton(removeRow, Card, RemoveInspectedBuilding);
        removeBuildingLabel = Label(Rect("Remove label", removeRow, Vector2.zero, new Vector2(.5f, .5f),
            Vector2.zero, Vector2.zero), "Удалить переход", 17, Light);
        removeBuildingLabel.rectTransform.anchorMax = Vector2.one;
        removeBuildingLabel.rectTransform.offsetMin = Vector2.zero;
        removeBuildingLabel.rectTransform.offsetMax = Vector2.zero;
        removeBuildingLabel.alignment = TextAlignmentOptions.Center;
        removeBuildingLabel.raycastTarget = false;
        CloseInspection();

        TextMeshProUGUI InspectionText(string name, int size, Color color, FontStyles style = FontStyles.Normal)
        {
            var text = Label(Rect(name, content, leftTop, leftTop, Vector2.zero, Vector2.zero), "", size, color, style);
            text.alignment = TextAlignmentOptions.TopLeft;
            WrapText(text);
            return text;
        }
    }

    void UpdateInspectionScale()
    {
        // Keep type usable in a narrow Game window while reserving space below the
        // panel for the construction button and above it for the margin.
        if (Screen.width < 1 || Screen.height < 1) return;
        float canvasScale = Mathf.Max(.01f, hudCanvas.scaleFactor);
        float widthFraction = Screen.width < Screen.height ? .90f : .52f;
        float widthLimit = Screen.width * widthFraction / InspectionWidth;
        float heightLimit = (Screen.height - 342f * canvasScale) / InspectionHeight;
        float physicalScale = Mathf.Min(Mathf.Max(.78f, canvasScale), Mathf.Min(widthLimit, heightLimit));
        float localScale = physicalScale / canvasScale;
        if (!Mathf.Approximately(inspectionPanel.localScale.x, localScale))
            inspectionPanel.localScale = Vector3.one * localScale;
    }

    static void AddScrollbar(ScrollRect scroll, Transform parent, float y, float height)
    {
        RectTransform track = Rect("Scrollbar", parent, Vector2.one, Vector2.one,
            new Vector2(-6f, y), new Vector2(7f, height));
        Fill(track, Card);
        var scrollbar = track.gameObject.AddComponent<Scrollbar>();
        scrollbar.direction = Scrollbar.Direction.BottomToTop;
        RectTransform thumb = Rect("Scrollbar thumb", track, Vector2.zero, Vector2.zero,
            Vector2.zero, Vector2.zero);
        scrollbar.handleRect = thumb;
        scrollbar.targetGraphic = Fill(thumb, Accent);
        scrollbar.value = 1f;
        scroll.verticalScrollbar = scrollbar;
        scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;
    }

    static void AddVerticalFlow(RectTransform root, int padding, float spacing, bool fitHeight = true)
    {
        var layout = root.gameObject.AddComponent<VerticalLayoutGroup>();
        layout.padding = new RectOffset(padding, padding, padding, padding);
        layout.spacing = spacing;
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = false;
        if (fitHeight) root.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
    }

    static void WrapText(TextMeshProUGUI text)
    {
        text.textWrappingMode = TextWrappingModes.Normal;
        text.overflowMode = TextOverflowModes.Masking;
        text.margin = new Vector4(2f, 0f, 6f, 0f);
    }

    IEnumerator RenderThumbnail(BuildingDefinition definition, System.Action<Texture> complete, BuildingInstance source = null)
    {
        return RenderStudio(definition.name, parent =>
        {
            var model=Instantiate(definition.prefab,parent.position,Quaternion.identity,parent);
            if(model.TryGetComponent(out PressureCorridor sample)) sample.BuildCatalogSample();
            if(HasPhysicalDock(definition.kind)) AddDisplayCaps(model);
            if(source!=null && model.TryGetComponent(out LunarLandingPad pad))
                pad.FitRamp(terrain,source.transform.position,source.transform.rotation,false);
            return model.transform;
        }, complete, () => ReferenceEquals(source,null) || (source!=null && inspectedBuilding==source));
    }

    IEnumerator RenderStudio(string title,System.Func<Transform,Transform> create,System.Action<Texture> complete,
        System.Func<bool> requested=null)
    {
        yield return null;
        while(lastThumbnailFrame==Time.frameCount) yield return null;
        if(requested!=null && !requested()) yield break;
        lastThumbnailFrame=Time.frameCount;
        const int studioLayer=29;
        Vector3 stage=new Vector3(thumbnailStageIndex++*512f,-24000f,0f);
        var studio=new GameObject("Thumbnail studio");
        studio.transform.SetParent(transform,false);
        studio.transform.position=stage;
        Transform model=create(studio.transform);
        foreach (Transform item in model.GetComponentsInChildren<Transform>()) item.gameObject.layer = studioLayer;
        foreach (Collider collider in model.GetComponentsInChildren<Collider>()) collider.enabled = false;

        var capture = new GameObject("Catalog camera", typeof(Camera)).GetComponent<Camera>();
        capture.transform.SetParent(studio.transform, false);
        capture.enabled = false;
        capture.cullingMask = 1 << studioLayer;
        capture.clearFlags = CameraClearFlags.SolidColor;
        capture.backgroundColor = new Color32(20, 35, 49, 255);
        capture.orthographic = true;
        capture.aspect = 2f;
        capture.nearClipPlane = .3f;
        capture.farClipPlane = 200f;
        var bounds = new Bounds(stage, Vector3.zero);
        foreach (Renderer renderer in model.GetComponentsInChildren<Renderer>())
            bounds.Encapsulate(renderer.bounds);
        float extent=Mathf.Max(1f,bounds.extents.magnitude);
        capture.transform.position=bounds.center+new Vector3(-1f,.74f,1.32f)*extent*1.65f;
        capture.farClipPlane=extent*8f+10f;
        capture.transform.LookAt(bounds.center);
        float halfFrame = 0f;
        for (int corner = 0; corner < 8; corner++)
        {
            Vector3 offset = Vector3.Scale(bounds.extents, new Vector3(
                (corner & 1) == 0 ? -1f : 1f, (corner & 2) == 0 ? -1f : 1f, (corner & 4) == 0 ? -1f : 1f));
            halfFrame = Mathf.Max(halfFrame, Mathf.Abs(Vector3.Dot(capture.transform.up, offset)),
                Mathf.Abs(Vector3.Dot(capture.transform.right, offset)) / capture.aspect);
        }
        capture.orthographicSize = halfFrame * 1.07f;
        capture.GetUniversalAdditionalCameraData().renderShadows = false;

        var key = new GameObject("Catalog key light", typeof(Light)).GetComponent<Light>();
        key.transform.SetParent(studio.transform, false);
        key.type = LightType.Point;
        key.transform.position = bounds.center + new Vector3(-.8f,1.25f,1.3f)*extent;
        key.cullingMask = 1 << studioLayer;
        key.color = new Color(1f, .95f, .86f);
        key.intensity = extent*extent*1.85f;
        key.range = extent*4f+5f;

        var shot = new RenderTexture(768, 384, 24, RenderTextureFormat.ARGB32)
        {
            name = title + " thumbnail",
            antiAliasing = 2
        };
        var request = new UniversalRenderPipeline.SingleCameraRequest { destination = shot };
        if (RenderPipeline.SupportsRenderRequest(capture, request) && shot.Create())
        {
            RenderPipeline.SubmitRenderRequest(capture, request);
            thumbnails.Add(shot);
            complete(shot);
        }
        else
        {
            Destroy(shot);
        }
        studio.SetActive(false);
        Destroy(studio);
    }

    static RectTransform Rect(string name, Transform parent, Vector2 anchor, Vector2 pivot, Vector2 offset, Vector2 size)
    {
        var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.anchorMin = rect.anchorMax = anchor;
        rect.pivot = pivot;
        rect.anchoredPosition = offset;
        rect.sizeDelta = size;
        return rect;
    }

    static Image Fill(RectTransform rect, Color color)
    {
        var image = rect.gameObject.AddComponent<Image>();
        image.color = color;
        return image;
    }

    static RawImage Thumbnail(RectTransform frame, Texture texture)
    {
        Vector2 center = new Vector2(.5f, .5f);
        var image = Picture(Rect("Thumbnail", frame, center, center, Vector2.zero, Vector2.zero), null);
        image.gameObject.AddComponent<AspectRatioFitter>().aspectMode = AspectRatioFitter.AspectMode.FitInParent;
        ShowThumbnail(image, texture);
        return image;
    }

    static void ShowThumbnail(RawImage image, Texture texture)
    {
        image.texture = texture;
        var fit = image.GetComponent<AspectRatioFitter>();
        fit.aspectRatio = texture != null ? texture.width / (float)texture.height : 2f;
    }

    static RawImage Picture(RectTransform rect, Texture2D texture)
    {
        var image = rect.gameObject.AddComponent<RawImage>();
        image.texture = texture;
        image.raycastTarget = false;
        return image;
    }

    static Button MakeButton(RectTransform rect, Color color, UnityEngine.Events.UnityAction action)
    {
        var image = Fill(rect, color);
        var button = rect.gameObject.AddComponent<Button>();
        button.targetGraphic = image;
        ColorBlock states = button.colors;
        states.highlightedColor = new Color(.9f, .97f, 1f);
        states.pressedColor = new Color(.67f, .78f, .84f);
        states.disabledColor = new Color(.55f, .62f, .65f);
        button.colors = states;
        button.onClick.AddListener(action);
        return button;
    }

    TextMeshProUGUI Label(RectTransform rect, string content, int size, Color color, FontStyles style = FontStyles.Normal)
    {
        bool wasActive=rect.gameObject.activeSelf;
        rect.gameObject.SetActive(false);
        var text = rect.gameObject.AddComponent<TextMeshProUGUI>();
        AssignLabelFont(text);
        text.text = content;
        text.fontSize = size;
        text.fontStyle = style;
        text.color = color;
        text.alignment = TextAlignmentOptions.Left;
        text.raycastTarget = false;
        rect.gameObject.SetActive(wasActive);
        return text;
    }

    void AssignLabelFont(TextMeshProUGUI label)
    {
        TMP_FontAsset asset=PrepareUiFont(uiFont)?uiFont:fallbackFont;
        label.font=asset;
        label.fontSharedMaterial=asset.material;
    }

    Vector2 MeasureLabel(TextMeshProUGUI label,string value,float width)
    {
        if(label.font==null || label.font.characterLookupTable==null) AssignLabelFont(label);
        return label.GetPreferredValues(value,width,float.PositiveInfinity);
    }

    void OnDestroy()
    {
        if(hudRoot!=null) hudRoot.SetActive(false);
        if(cornerSprite!=null)
        {
            Destroy(cornerSprite.texture);
            Destroy(cornerSprite);
        }
        if(catalogBuildings!=null && catalogBuildings.TryGetValue(BuildingKind.UnitedStatesFlag,out var flag))
        {
            if(flag.prefab!=null)
                foreach(var mesh in flag.prefab.GetComponentsInChildren<MeshFilter>(true)) Destroy(mesh.sharedMesh);
            Destroy(flag);
        }
        if(catalogBuildings!=null && catalogBuildings.TryGetValue(BuildingKind.LunarAirport,out var airport))
        {
            if(airport.prefab!=null) Destroy(airport.prefab.GetComponent<MeshFilter>().sharedMesh);
            Destroy(airport);
        }
        DisposeSolarSystem();
        DisposeCarrierEffects();
        if(memorialMaterial!=null) Destroy(memorialMaterial);
        if (earthSurface != null) Destroy(earthSurface);
        if (moonSurface != null) Destroy(moonSurface);
        if (tint != null) Destroy(tint);
        if (inspectionTint != null) Destroy(inspectionTint);
        if (solarZoneMaterial != null) Destroy(solarZoneMaterial);
        if (landingHazardMaterial != null) Destroy(landingHazardMaterial);
        if (depositMaterial != null) Destroy(depositMaterial);
        if (conveyorGlass != null) Destroy(conveyorGlass);
        foreach (Material material in operationsMaterials.Values) Destroy(material);
        foreach (Material material in ghostMaterials) Destroy(material);
        foreach (RenderTexture thumbnail in thumbnails)
        {
            thumbnail.Release();
            Destroy(thumbnail);
        }
        DisposePerformance();
        ReleaseUiFont();
    }

    static bool PrepareUiFont(TMP_FontAsset asset)
    {
        if(asset==null || asset.material==null || asset.atlasTextures==null ||
            asset.atlasTextures.Length==0 || asset.atlasTextures[0]==null) return false;
        // The lookup table initializes the serialized font definition on first access.
        return asset.characterLookupTable!=null;
    }

    void ReleaseUiFont()
    {
        if (!ownsUiFont || uiFont==null) return;
        if(uiFont.atlasTextures!=null)
            foreach (Texture2D atlas in uiFont.atlasTextures)
                if (atlas != null) Destroy(atlas);
        Destroy(uiFont.material);
        Destroy(uiFont);
        ownsUiFont=false;
    }
}
