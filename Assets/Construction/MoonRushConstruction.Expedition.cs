using System.Collections.Generic;
using UnityEngine;

public sealed partial class MoonRushConstruction
{
    ExpeditionSelection expeditionSelection;
    float nextExpeditionRefresh;
    readonly Dictionary<(ExpeditionObject kind, int index), Texture> expeditionPortraits =
        new Dictionary<(ExpeditionObject kind, int index), Texture>();
    readonly HashSet<(ExpeditionObject kind, int index)> pendingPortraits =
        new HashSet<(ExpeditionObject kind, int index)>();

    void InspectExpedition(ExpeditionSelection selection)
    {
        if(expeditionSelection.Root==selection.Root) return;
        CloseInspection();
        SetCatalogOpen(false);
        expeditionSelection=selection;
        inspectionTitle.text=selection.Kind==ExpeditionObject.Wreck?"Обломки ракеты":selection.Kind==ExpeditionObject.Rocket && selection.Index==1?"Falcon 9":ExpeditionDossier.Title(selection);
        inspectionDescription.text=selection.Kind==ExpeditionObject.Wreck?operations.WreckDescription(selection.Root):selection.Kind==ExpeditionObject.Rocket?(operations.ParkedExpeditionManifest(selection.Root)??operations.ActiveRocketManifest()):
            ExpeditionDossier.Description(selection);
        inspectionPower.text="";
        inspectionCharacteristics.text="";
        RefreshRocketRemoval();
        var key=(selection.Kind,selection.Index);
        expeditionPortraits.TryGetValue(key,out Texture photo);
        if(selection.Passenger?.Person is ColonyPersonnel.Member member)
            photo=FlightPicture("Portrait"+System.Array.IndexOf(personnel.Members,member));
        ShowThumbnail(inspectionImage,photo);
        inspectionImage.enabled=photo!=null;
        if(photo==null && selection.Kind!=ExpeditionObject.Wreck && pendingPortraits.Add(key))
            StartCoroutine(RenderStudio(inspectionTitle.text,parent=>operations.CreatePortrait(selection,parent),picture=>
            {
                expeditionPortraits[key]=picture;
                if(expeditionSelection.Active && expeditionSelection.Kind==key.Item1 && expeditionSelection.Index==key.Item2)
                {
                    inspectionImage.enabled=true;
                    ShowThumbnail(inspectionImage,picture);
                }
            }, () =>
            {
                pendingPortraits.Remove(key);
                return expeditionSelection.Active && expeditionSelection.Kind==key.Item1 && expeditionSelection.Index==key.Item2;
            }));
        inspectionPanel.gameObject.SetActive(true);
        nextExpeditionRefresh=0f;
        RefreshExpeditionCard();
        UpdateInspectionScale();
        ResetInspectionScroll();
    }

    void RefreshRocketRemoval()
    {
        bool wreck=expeditionSelection.Kind==ExpeditionObject.Wreck;
        bool removable=wreck || expeditionSelection.Kind==ExpeditionObject.Rocket && operations!=null &&
            operations.IsParkedExpedition(expeditionSelection.Root);
        removeBuildingButton.gameObject.SetActive(removable);
        if(removable && !removalPending) removeBuildingLabel.text=wreck?"Убрать обломки":"Убрать ракету";
    }

    void RefreshExpeditionCard()
    {
        if(ReferenceEquals(expeditionSelection.Root,null)) return;
        if(!expeditionSelection.Active)
        {
            CloseInspection();
            return;
        }
        if(Time.unscaledTime<nextExpeditionRefresh) return;
        nextExpeditionRefresh=Time.unscaledTime+.4f;
        RefreshRocketRemoval();
        string activity=operations.CurrentActivity(expeditionSelection);
        if(expeditionSelection.Passenger?.Person is ColonyPersonnel.Member member && member.Arrival>=0)
        {
            double spent=System.Math.Max(0,colonyDay-member.Arrival);
            string currentActivity=activity;
            activity=$"{member.Profile}\nНа Луне {spent:F1} сут. · срок {colonyBalance.expeditionDays:F0} сут."+
                $" · осталось {System.Math.Max(0,colonyBalance.expeditionDays-spent):F1} сут.";
            if(member.Assignment!=null) activity+="\nНазначение: "+member.Assignment;
            activity+="\nТекущее занятие: "+currentActivity;
        }
        if(inspectionStock.text!=activity) inspectionStock.text=activity;
        inspectionStock.gameObject.SetActive(activity.Length>0);
    }
}
