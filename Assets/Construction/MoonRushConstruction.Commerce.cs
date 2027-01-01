using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed partial class MoonRushConstruction
{
    const float CommercialAscentSeconds=8f;
    RectTransform returnPanel;
    TextMeshProUGUI returnSummary,returnStepLabel,returnHeading,lastReturnCargo;
    readonly TextMeshProUGUI[] returnQuantities=new TextMeshProUGUI[4];
    readonly int[] returnAmounts=new int[4];
    readonly string[] returnNames={"Лунные образцы","Переработанное сырьё","Топливо на продажу","Своё топливо для запуска"};
    readonly Dictionary<string,(Transform root,Transform exhaust)> returnVehicles=new();
    int returnStep=100;
    Transform returnRocket;
    string followedReturn;
    Action restoreReturnCamera;

    void CreateReturnControls(Transform canvas)
    {
        returnPanel=Rect("Обратный рейс Starship",canvas,Middle,Middle,Vector2.zero,new Vector2(560,415));
        Round(Fill(returnPanel,HudSurface));
        returnHeading=StatLabel(returnPanel,"Обратный рейс Starship",20,10,480,30,22,Light,FontStyles.Bold);
        var close=Rect("Отмена",returnPanel,TopLeft,TopLeft,new Vector2(506,-9),new Vector2(40,34));
        HudButton(close,()=>returnPanel.gameObject.SetActive(false));
        Centered(close,"×",18,Light);
        for(int i=0;i<returnAmounts.Length;i++)
        {
            int index=i;
            int y=53+i*40;
            var caption=StatLabel(returnPanel,returnNames[i],16,y,255,31,15,Light);
            if(i==3) lastReturnCargo=caption;
            var minus=Rect("Уменьшить",returnPanel,TopLeft,TopLeft,new Vector2(274,-y),new Vector2(34,31));
            var plus=Rect("Увеличить",returnPanel,TopLeft,TopLeft,new Vector2(510,-y),new Vector2(34,31));
            HudButton(minus,()=>ChangeReturnAmount(index,-returnStep));
            HudButton(plus,()=>ChangeReturnAmount(index,returnStep));
            Centered(minus,"−",16,Light); Centered(plus,"+",16,Light);
            returnQuantities[i]=StatLabel(returnPanel,"",314,y,185,31,14,StatsMint);
        }
        var step=Rect("Шаг выбора",returnPanel,TopLeft,TopLeft,new Vector2(16,-213),new Vector2(150,29));
        HudButton(step,()=>
        {
            returnStep=returnStep==1?10:returnStep==10?100:returnStep==100?1000:1;
            returnStepLabel.text=$"Шаг · {returnStep} кг";
        });
        returnStepLabel=Centered(step,$"Шаг · {returnStep} кг",13,Light);
        returnSummary=StatLabel(returnPanel,"",16,247,528,108,14,Light);
        var launch=Rect("Подтвердить обратный вылет",returnPanel,TopLeft,TopLeft,new Vector2(16,-365),new Vector2(528,36));
        HudButton(launch,LaunchReturn);
        Centered(launch,"Подтвердить обратный вылет",16,StatsMint);
        returnPanel.gameObject.SetActive(false);
    }

    ParkedShuttle ReturnShuttle=>parkedShuttles.Find(shuttle=>shuttle.Root==returnRocket && shuttle.Airport!=null);
    BuildingInstance ReturnSite()=>ReturnShuttle?.Airport??operations?.ReturnLaunchPad(returnRocket);
    int ReturnCapacity=>ReturnShuttle!=null?ShuttleConfiguration.PayloadKg:colonyBalance.largeMass;
    long QuotedReturnPrice=>ReturnShuttle!=null?ShuttleConfiguration.ReturnLaunch:LunarEconomy.ReturnCost(returnAmounts[3]);
    static float CommercialAscent(LunarEconomy.ReturnFlight flight)=>flight.shuttleId!=null?
        ShuttleConfiguration.DepartureSeconds:CommercialAscentSeconds;

    void OpenReturnControls()=>OpenReturnControls(expeditionSelection.Root);

    void OpenReturnControls(Transform root)
    {
        returnRocket=root;
        if(ReturnSite()==null) return;
        returnHeading.text=ReturnShuttle!=null?"Обратный рейс Space Shuttle":"Обратный рейс Starship";
        lastReturnCargo.text=ReturnShuttle!=null?"Необработанное сырьё":returnNames[3];
        Array.Clear(returnAmounts,0,returnAmounts.Length);
        returnPanel.gameObject.SetActive(true);
        returnPanel.SetAsLastSibling();
        RefreshReturnQuote();
    }

    int ExportSampleAllowance()
    {
        int committed=economy.samplesSold;
        foreach(var flight in commercialFlights) committed+=flight.samples;
        return Math.Max(0,LunarEconomy.OpenSampleDemand+industry.Surveys*LunarEconomy.ContractSampleKg-committed);
    }

    int AvailableForReturn(int index,BuildingInstance pad) => index switch
    {
        0=>Math.Min(industry.ExportSamples,ExportSampleAllowance()),
        1=>(int)industry.ExportStock(ColonyIndustry.Resource.Refined),
        2=>Math.Max(0,(int)industry.ExportStock(ColonyIndustry.Resource.Fuel)-(ReturnShuttle!=null?0:returnAmounts[3])),
        _ when ReturnShuttle!=null=>(int)industry.ExportStock(ColonyIndustry.Resource.Ore),
        _=>Math.Max(0,Math.Min(LunarEconomy.ReturnFuelKg,
            Math.Min((int)industry.ExportStock(ColonyIndustry.Resource.Fuel,pad),
                (int)industry.ExportStock(ColonyIndustry.Resource.Fuel)-returnAmounts[2])))
    };

    int ReturnCargoMass => returnAmounts[0]+returnAmounts[1]+returnAmounts[2]+(ReturnShuttle!=null?returnAmounts[3]:0);
    long ReturnRevenue => returnAmounts[0]*LunarEconomy.SalePerKg[0]+returnAmounts[1]*LunarEconomy.SalePerKg[1]+
        returnAmounts[2]*LunarEconomy.SalePerKg[2];

    void ChangeReturnAmount(int index,int change)
    {
        var pad=ReturnSite();
        if(pad==null) return;
        int maximum=AvailableForReturn(index,pad);
        if(index<3 || ReturnShuttle!=null) maximum=Math.Min(maximum,ReturnCapacity-ReturnCargoMass+returnAmounts[index]);
        returnAmounts[index]=Mathf.Clamp(returnAmounts[index]+change,0,Math.Max(0,maximum));
        RefreshReturnQuote();
    }

    void RefreshReturnQuote()
    {
        if(returnPanel==null || !returnPanel.gameObject.activeSelf) return;
        var pad=ReturnSite();
        if(pad==null || travelScreen!=0) {returnPanel.gameObject.SetActive(false); return;}
        for(int i=0;i<returnAmounts.Length;i++)
            returnQuantities[i].text=$"{returnAmounts[i]:N0} / {AvailableForReturn(i,pad):N0} кг";
        long price=QuotedReturnPrice;
        returnSummary.text=ReturnShuttle!=null?
            $"Груз {ReturnCargoMass:N0} / {ReturnCapacity:N0} кг · рейс {Cash(price)}"+
            $"\nВыручка {Cash(ReturnRevenue)} · итог {Cash(ReturnRevenue-price)}"+
            "\nНеобработанное сырьё перевозится без начисления выручки.":
            $"Груз {ReturnCargoMass:N0} / {ReturnCapacity:N0} кг · ожидаемая выручка {Cash(ReturnRevenue)}"+
            $"\nПодготовка {Cash(LunarEconomy.ReturnPreparation)} · покупка топлива {Cash(price-LunarEconomy.ReturnPreparation)}"+
            $"\nИтого {Cash(price)} · остаток {Cash(flightBudget-price)}"+
            $"\nСпрос на образцы {ExportSampleAllowance():N0} кг";
        returnSummary.color=flightBudget>=price?Light:StatsRed;
    }

    void LaunchReturn()
    {
        var pad=ReturnSite();
        if(pad==null || ReturnCargoMass>ReturnCapacity) return;
        for(int i=0;i<returnAmounts.Length;i++)
            if(returnAmounts[i]>AvailableForReturn(i,pad))
            {
                Notify(NoticeKind.Warning,"Запасы или доступный спрос изменились. Уточните груз рейса.");
                RefreshReturnQuote();
                return;
            }
        long price=QuotedReturnPrice;
        if(!CanPay(price)) return;
        var shuttle=ReturnShuttle;
        float ascent=shuttle!=null?ShuttleConfiguration.DepartureSeconds:CommercialAscentSeconds;
        var flight=new LunarEconomy.ReturnFlight
        {
            id=$"ЛЗ-{++economy.nextReturn:000}",samples=returnAmounts[0],refined=returnAmounts[1],fuel=returnAmounts[2],
            shuttleId=shuttle?.Save.id,airportId=shuttle?.Save.airportId,ore=shuttle!=null?returnAmounts[3]:0,
            revenue=ReturnRevenue, duration=Mathf.Max(1f,transitSeconds)+ascent,
            origin=MoonPosition(Time.time+ascent),launchPosition=shuttle!=null?pad.transform.position:returnRocket.position,
            launchRotation=shuttle!=null?pad.transform.rotation:returnRocket.rotation
        };
        if(shuttle!=null)
        {
            var exhaust=shuttle.Root.Find("Shuttle engine plumes");
            returnVehicles.Add(flight.id,(shuttle.Root,exhaust));
            parkedShuttles.Remove(shuttle);

        }
        else if(!operations.RemoveParkedExpedition(returnRocket)) return;
        industry.WithdrawSamples(flight.samples);
        industry.WithdrawExport(ColonyIndustry.Resource.Refined,flight.refined);
        if(shuttle!=null) industry.WithdrawExport(ColonyIndustry.Resource.Ore,flight.ore);
        else industry.WithdrawExport(ColonyIndustry.Resource.Fuel,returnAmounts[3],pad);
        industry.WithdrawExport(ColonyIndustry.Resource.Fuel,flight.fuel);
        commercialFlights.Add(flight);
        if(shuttle!=null)
        {
            if(flight.samples+flight.refined+flight.fuel+flight.ore>0)
                ArchiveNotice(NoticeKind.Information,$"Коммерческий груз погружен на Space Shuttle · рейс {flight.id}.");
            ArchiveNotice(NoticeKind.Information,$"Space Shuttle отправился на Землю · рейс {flight.id}.");
        }
        followedReturn=flight.id;
        long savings=(shuttle!=null?0:returnAmounts[3])*LunarEconomy.ReturnFuelPerKg;
        if(shuttle!=null) RecordMoney("Запуск Space Shuttle с Луны · "+flight.id,LunarEconomy.Category.Launch,-price);
        else RecordMoney("Запуск Starship с Луны · "+flight.id,LunarEconomy.Category.Launch,-price,
            $"Подготовка {Cash(LunarEconomy.ReturnPreparation)}\nПолный запас топлива {Cash(LunarEconomy.ReturnFuelKg*LunarEconomy.ReturnFuelPerKg)}"+
            $"\nСобственное топливо {returnAmounts[3]:N0} кг · экономия {Cash(savings)}"+
            $"\nПокупка топлива {Cash(price-LunarEconomy.ReturnPreparation)}",savings);
        returnPanel.gameObject.SetActive(false);
        CloseInspection();
        SaveWorld();
    }

    bool CommercialPadInUse(BuildingInstance pad)
    {
        foreach(var flight in commercialFlights)
            if(flight.shuttleId==null && flight.elapsed<CommercialAscentSeconds &&
                Vector3.ProjectOnPlane(flight.launchPosition-pad.transform.position,Vector3.up).sqrMagnitude<169f)
                return true;
        return false;
    }

    void DestroyCommercialLaunches(Vector3 impact)
    {
        for(int i=commercialFlights.Count-1;i>=0;i--)
        {
            var flight=commercialFlights[i];
            if(flight.elapsed>=CommercialAscent(flight) ||
                !LandingHazard.Overlaps(impact,landingHazardRadius,flight.launchPosition,0f)) continue;
            if(returnVehicles.TryGetValue(flight.id,out var model) && model.root!=null) Destroy(model.root.gameObject);
            returnVehicles.Remove(flight.id);
            RestoreCommercialCamera(flight.id);
            commercialFlights.RemoveAt(i);
            ArchiveNotice(NoticeKind.Emergency,"Обратный рейс "+flight.id+" уничтожен при аварии. Выручка не начислена.");
        }
    }

    void TickCommercialFlights()
    {
        for(int i=commercialFlights.Count-1;i>=0;i--)
        {
            var flight=commercialFlights[i];
            if(flight.shuttleId!=null && flight.elapsed<CommercialAscent(flight) && ShuttleAirport(flight.airportId)==null)
            {
                if(returnVehicles.TryGetValue(flight.id,out var lost) && lost.root!=null) Destroy(lost.root.gameObject);
                returnVehicles.Remove(flight.id);
                commercialFlights.RemoveAt(i);
                RestoreCommercialCamera(flight.id);
                ArchiveNotice(NoticeKind.Emergency,$"Рейс {flight.id} потерян: аэропорт удалён во время взлёта. Выручка не начислена.");
                SaveWorld();
                continue;
            }
            flight.elapsed+=Time.deltaTime;
            if(flight.elapsed<CommercialAscent(flight))
            {
                if(!returnVehicles.TryGetValue(flight.id,out var model))
                {
                    if(flight.shuttleId!=null)
                    {
                        var shuttle=ShuttleModels.Shuttle(transform,OperationsMaterial);
                        model=(shuttle.root,shuttle.exhaust);
                    }
                    else
                    {
                        var rocket=new LunarVehicleModels(OperationsMaterial).Rocket(transform,false);
                        model=(rocket.root,rocket.exhaust);
                    }
                    returnVehicles.Add(flight.id,model);
                    model.root.SetPositionAndRotation(flight.launchPosition,flight.launchRotation);
                    if(followedReturn==flight.id && travelScreen==0 && travelControls!=null)
                    {
                        Transform subject=model.root;
                        restoreReturnCamera=travelControls.FollowDeparture(()=>subject);
                    }
                }
                else if(model.root==null)
                {
                    commercialFlights.RemoveAt(i);
                    returnVehicles.Remove(flight.id);
                    RestoreCommercialCamera(flight.id);
                    ArchiveNotice(NoticeKind.Emergency,"Обратный рейс "+flight.id+" потерян. Выручка не начислена.");
                    SaveWorld();
                    continue;
                }
                float time=flight.elapsed;
                if(flight.shuttleId!=null)
                {
                    PositionShuttleDeparture(flight,model.root);
                    model.root.Find("Retractable landing gear").gameObject.SetActive(time<15.5f);
                }
                else model.root.SetPositionAndRotation(flight.launchPosition+Vector3.up*(time*time*3f),flight.launchRotation);
                model.exhaust.gameObject.SetActive(flight.shuttleId==null || time>=ShuttleConfiguration.DepartureRollStart);
                continue;
            }
            if(returnVehicles.TryGetValue(flight.id,out var ascent))
            {
                RestoreCommercialCamera(flight.id);
                if(ascent.root!=null) Destroy(ascent.root.gameObject);
                returnVehicles.Remove(flight.id);
            }
            if(flight.elapsed<flight.duration) continue;
            // Remove the arrival before posting the credit so a save cannot retain a paid flight.
            commercialFlights.RemoveAt(i);
            economy.samplesSold+=flight.samples;
            if(flight.shuttleId!=null) (economy.reusableShuttles??=new List<string>()).Add(flight.shuttleId);
            RecordMoney("Груз прибыл на Землю · "+flight.id,LunarEconomy.Category.Commerce,flight.revenue,
                $"Образцы {flight.samples:N0} кг · концентрат {flight.refined:N0} кг · топливо {flight.fuel:N0} кг"+(flight.shuttleId!=null?$" · сырьё {flight.ore:N0} кг":""));
            ArchiveNotice(NoticeKind.Positive,$"Центр управления полётами\nРейс {flight.id} прибыл на Землю. Выручка {Cash(flight.revenue)}.");
            SaveWorld();
        }
    }

    void RestoreCommercialCamera(string flight)
    {
        if(followedReturn!=flight) return;
        restoreReturnCamera?.Invoke();
        restoreReturnCamera=null;
        followedReturn=null;
    }

    void DrawCommercialFlights(float lineWidth)
    {
        int markerIndex=0;
        foreach(var flight in commercialFlights)
        {
            if(flight.elapsed<CommercialAscent(flight)) continue;
            if(markerIndex==returnMarkers.Count)
            {
                returnRoutes.Add(CreateTransferRoute("Обратная траектория"));
                returnMarkers.Add(Picture(Rect("Starship → Земля",orbitalWorld,Vector2.zero,Middle,Vector2.zero,new Vector2(32f,39f)),transportIcon));
                returnMarkers[markerIndex].raycastTarget=false;
            }
            float progress=Mathf.Clamp01((flight.elapsed-CommercialAscent(flight))/(flight.duration-CommercialAscent(flight)));
            var marker=returnMarkers[markerIndex];
            var route=returnRoutes[markerIndex++];
            marker.texture=flight.shuttleId!=null?ShuttleIcon:transportIcon;
            marker.gameObject.SetActive(true);
            route.Root.gameObject.SetActive(true);
            marker.rectTransform.anchoredPosition=TransferPoint(1f-progress,flight.origin);
            marker.rectTransform.localRotation=Quaternion.Euler(0,0,TransferHeading(1f-progress,flight.origin)+180f);
            DrawTransfer(route,flight.origin,progress,lineWidth,true);
        }
        for(int i=markerIndex;i<returnMarkers.Count;i++)
        {
            returnMarkers[i].gameObject.SetActive(false);
            returnRoutes[i].Root.gameObject.SetActive(false);
        }
    }
}
