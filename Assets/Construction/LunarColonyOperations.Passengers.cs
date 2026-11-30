using System.Collections.Generic;
using UnityEngine;

internal sealed partial class LunarColonyOperations
{
    readonly List<Agent> arrivedCrew=new List<Agent>();
    Transform passengerStairs;
    int arrivalFlight=-1, departedSeats;
    float freightStart=-1f;

    const float PassengerStairRun=6.12f/LunarVehicleModels.RocketBeamScale;

    bool ArrivalCrewClear()
    {
        if(departedSeats<delivery.CrewManifest.Count) return false;
        foreach(var agent in arrivedCrew)
            if(agent.Disembarking) return false;
        return true;
    }

    enum ArrivalTask { InspectPad, SurveyStorage, CheckGear, CheckEquipment, CollectSample, SurveyTerrain }

    sealed class ArrivalDuty
    {
        internal readonly Queue<ArrivalTask> Tasks=new Queue<ArrivalTask>(6);
        internal BuildingInstance Pad;
        internal Vector3 Anchor, Target, LastPosition;
        internal ArrivalTask Current;
        internal float NextPlan, Until, ProgressAt, BestDistance, LastApproach;
        internal bool Assigned, Working, OnApron, LeavingApron, HasVisitedTerrain;
        internal int Visit, FailedPlans;
    }

    string ArrivalActivity(Agent agent)
    {
        if(agent.Disembarking) return "Спускается с борта";
        foreach(var transfer in transfers)
        {
            if(transfer.Worker!=agent) continue;
            return transfer.Leg==2?"Переносит контейнер к месту хранения":
                liftOwner==transfer?"Управляет грузовым подъёмником":"Идёт к грузовому люку";
        }
        if(agent.CarryingSample) return "Несёт образец в пункт приёма";
        var duty=agent.Arrival;
        if(duty==null || !duty.Assigned) return "Выбирает рабочий участок";
        string label=duty.Current switch
        {
            ArrivalTask.InspectPad=>"Осматривает посадочную площадку",
            ArrivalTask.SurveyStorage=>"Проверяет грунт в зоне разгрузки",
            ArrivalTask.CheckGear=>"Проверяет посадочные опоры",
            ArrivalTask.CheckEquipment=>"Осматривает оборудование",
            ArrivalTask.CollectSample=>"Собирает лунный образец",
            _=>"Исследует поверхность Луны"
        };
        return duty.Working?label:"Идёт к рабочему участку";
    }

    void TickArrivalDuties()
    {
        foreach(var agent in arrivedCrew)
        {
            if(agent.Disembarking || WorkingCargo(agent)) continue;
            var duty=agent.Arrival;
            if(duty==null) continue;
            if(StaffingEnabled && agent.Passenger?.Person is ColonyPersonnel.Member && TickAssignedCrew(agent)) continue;
            float now=Time.time;
            Vector3 position=agent.Model.Root.position;

            if(agent.CarryingSample)
            {
                if(agent.Route.Count>0) Step(agent,.92f,true,false);
                else if(now>=agent.Next && planFrame!=Time.frameCount)
                {
                    planFrame=Time.frameCount;
                    RouteSampleDelivery(agent,agent.Passenger.Seat,false);
                }
                if(!agent.CarryingSample || now>duty.Until+45f)
                {
                    agent.CarryingSample=agent.HasDestination=false;
                    FinishArrivalDuty(agent,duty,now);
                }
                continue;
            }

            if(!duty.Assigned)
            {
                if(now<duty.NextPlan) continue;
                AssignArrivalDuty(agent,duty,now);
            }
            else if(duty.Working)
            {
                if(now>=duty.Until)
                {
                    if(duty.Current==ArrivalTask.CollectSample && agent.Sample!=null &&
                        agent.Sample.gameObject.activeSelf)
                    {
                        agent.CarryingSample=true;
                        agent.SampleSite=position;
                        agent.HasDestination=false;
                        agent.Next=now;
                        agent.HasWork=false;
                        continue;
                    }
                    FinishArrivalDuty(agent,duty,now);
                    continue;
                }
                agent.HasWork=true;
                if(duty.Current==ArrivalTask.CollectSample)
                {
                    if(agent.Sample==null) agent.Sample=models.Sample(agent.Model.Tool);
                    agent.Sample.gameObject.SetActive(now>=duty.Until-1.15f);
                }
                Animate(agent,0,true,false);
                continue;
            }

            if(!duty.OnApron)
            {
                float remaining=(duty.Target-position).magnitude;
                if(remaining<duty.BestDistance-.6f)
                {
                    duty.BestDistance=remaining;
                    duty.LastApproach=now;
                }
                else if(now-duty.LastApproach>17f)
                {
                    FinishArrivalDuty(agent,duty,now);
                    continue;
                }
            }
            if(agent.Route.Count>0)
            {
                agent.OnRamp=duty.OnApron;
                Step(agent,.99f,true,false);
                agent.OnRamp=false;
                if(agent.Route.Count==0 && duty.LeavingApron)
                {
                    duty.OnApron=duty.LeavingApron=false;
                    duty.HasVisitedTerrain=true;
                    duty.LastApproach=now;
                }
                if((position-duty.LastPosition).sqrMagnitude>.09f)
                {
                    duty.LastPosition=position;
                    duty.ProgressAt=now;
                }
                if(now-duty.ProgressAt>3f)
                    FinishArrivalDuty(agent,duty,now);
                continue;
            }

            if((duty.Target-position).sqrMagnitude<.40f)
            {
                duty.Working=true;
                duty.Until=now+2.8f+(agent.Passenger.Seat%3)*.45f;
                agent.Task=duty.Current==ArrivalTask.CollectSample || duty.Current==ArrivalTask.SurveyStorage?0:
                    duty.Current==ArrivalTask.CheckGear?1:2;
                continue;
            }
            if(now<duty.NextPlan || planFrame==Time.frameCount) continue;
            planFrame=Time.frameCount;
            duty.NextPlan=now+.55f;
            if(!FindStep(agent,duty.Target,false) && ++duty.FailedPlans>=3)
                FinishArrivalDuty(agent,duty,now);
        }
    }

    bool TickAssignedCrew(Agent agent)
    {
        var member=agent.Passenger.Person;
        int lane=(agent.Passenger.Seat-1)%3;
        float now=Time.time;
        if(agent.EnteringBase || agent.LeavingBase)
        {
            if(agent.Route.Count>0)
            {
                Step(agent,.88f,true,false);
                return true;
            }
            agent.OnRamp=false;
            agent.IndoorArrival=agent.EnteringBase;
            agent.EnteringBase=agent.LeavingBase=false;
            agent.Arrival.Assigned=false;
            agent.Arrival.Working=false;
            agent.Arrival.Tasks.Clear();
            agent.Next=now+2f;
            SetArrivedSuit(agent,lane,!agent.IndoorArrival);
            if(agent.IndoorArrival) agent.Room=agent.Airlock;
            return true;
        }
        if(agent.IndoorArrival)
        {
            if(agent.Room==null) return true;
            if(agent.Route.Count>0) Step(agent,.98f,false,false);
            else if(now>=agent.Next)
            {
                if(agent.ExteriorDuty && agent.Room.Kind==BuildingKind.AirlockCapsule &&
                    TryExitAirlock(agent.Room,lane,out Vector3 inside))
                {
                    agent.Airlock=agent.Room;
                    SetArrivedSuit(agent,lane,true);
                    agent.Route.Enqueue(inside);
                    for(int step=0;step<=8;step++) agent.Route.Enqueue(AirlockStep(agent.Airlock,lane,step));
                    agent.LeavingBase=agent.OnRamp=true;
                    closeAirlockAt=now+18f;
                    return true;
                }
                agent.Trips++;
                agent.ExteriorDuty=member.Profession==CrewProfession.Engineer && agent.Trips%5==0;
                BuildingKind goal=agent.ExteriorDuty?BuildingKind.AirlockCapsule:
                    agent.Trips%3==0?BuildingKind.Habitat:member.Workplace??BuildingKind.Habitat;
                var route=FindWorkRoute(agent.Room,goal);
                if(route.Count>0) FollowInteriorRoute(agent,route,lane);
                agent.HasWork=agent.Room.Kind!=BuildingKind.Habitat && agent.Room.EffectiveWork>0;
                agent.Task=agent.Room.Kind==BuildingKind.Greenhouse?2:1;
                agent.Next=now+12f;
            }
            else Animate(agent,0,false,false);
            return true;
        }

        if(delivery.State==LunarDelivery.Stage.Unloading || agent.CarryingSample ||
            !agent.Arrival.HasVisitedTerrain || agent.ExteriorDuty && agent.Arrival.Visit%4!=0) return false;
        if(!member.Workplace.HasValue && member.Profession!=CrewProfession.Dispatcher) return false;
        var airlock=agent.Airlock;
        if(airlock==null)
        {
            if(now<agent.NextAirlockCheck) return false;
            agent.NextAirlockCheck=now+3f;
            airlock=Find(BuildingKind.AirlockCapsule);
            if(airlock==null) return false;
            if(FindWorkRoute(airlock,member.Workplace??BuildingKind.CommandPost).Count==0 &&
                FindWorkRoute(airlock,BuildingKind.Habitat).Count==0) return false;
            agent.Airlock=airlock;
            agent.Route.Clear();
        }
        Vector3 entry=AirlockStep(airlock,lane,8);
        if(Vector3.Distance(agent.Model.Root.position,entry)<1.65f && TryExitAirlock(airlock,lane,out _))
        {
            agent.Route.Clear();
            agent.Airlock=airlock;
            for(int step=8;step>=0;step--) agent.Route.Enqueue(AirlockStep(airlock,lane,step));
            agent.ExteriorDuty=false;
            agent.HasWork=false;
            agent.EnteringBase=agent.OnRamp=true;
            closeAirlockAt=now+18f;
        }
        else if(agent.Route.Count>0) Step(agent,.92f,true,false);
        else if(planFrame!=Time.frameCount && now>=agent.Next)
        {
            planFrame=Time.frameCount;
            if(!FindStep(agent,entry,false)) agent.Next=now+.8f;
        }
        return true;
    }

    void SetArrivedSuit(Agent agent,int lane,bool suitedModel)
    {
        var previous=agent.Model.Root;
        agent.Model=models.Person(transform,suitedModel,lane);
        agent.Model.Root.SetPositionAndRotation(previous.position,previous.rotation);
        agent.Sample=null;
        Destroy(previous.gameObject);
    }

    void AssignArrivalDuty(Agent agent,ArrivalDuty duty,float now)
    {
        if(duty.Tasks.Count==0)
        {
            var role=agent.Passenger.Person?.Profession;
            if(!StaffingEnabled || !role.HasValue || role==CrewProfession.Scientist)
            {
                duty.Tasks.Enqueue(ArrivalTask.SurveyTerrain);
                duty.Tasks.Enqueue(ArrivalTask.CollectSample);
            }
            duty.Tasks.Enqueue(ArrivalTask.CheckEquipment);
        }
        duty.Current=duty.Tasks.Dequeue();
        if(duty.Current==ArrivalTask.CheckGear &&
            (duty.HasVisitedTerrain || duty.Pad!=launchPad || delivery.State!=LunarDelivery.Stage.Unloading))
            duty.Current=ArrivalTask.SurveyTerrain;
        duty.Assigned=true;
        duty.OnApron=duty.LeavingApron=false;
        duty.Visit++;
        duty.FailedPlans=0;
        duty.LastPosition=agent.Model.Root.position;
        duty.ProgressAt=duty.LastApproach=now;
        duty.BestDistance=float.PositiveInfinity;
        duty.NextPlan=now;
        bool deckTask=duty.Current==ArrivalTask.InspectPad || duty.Current==ArrivalTask.CheckGear ||
            duty.Current==ArrivalTask.CheckEquipment && !duty.HasVisitedTerrain;
        if(duty.Pad!=null && !duty.HasVisitedTerrain)
        {
            int seat=agent.Passenger.Seat-1;
            float angle=(.17f+seat*.11f+(duty.Visit%4)*.025f);
            var ring=new Vector3(-Mathf.Cos(angle),0,Mathf.Sin(angle));
            float radius=duty.Current==ArrivalTask.CheckGear?13.5f:16.7f;
            Vector3 deck=Local(duty.Pad,ring.x*radius,.55f,-ring.z*radius);
            Vector3 local=duty.Pad.transform.InverseTransformPoint(agent.Model.Root.position);
            if(local.x>-15.4f)
                agent.Route.Enqueue(Local(duty.Pad,-16.6f,.55f,local.z));
            duty.OnApron=true;
            if(deckTask)
            {
                duty.Target=deck;
                agent.Route.Enqueue(deck);
                return;
            }
            duty.LeavingApron=true;
            agent.Route.Enqueue(Local(duty.Pad,ring.x*18.8f,.53f,-ring.z*18.8f));
            agent.Route.Enqueue(Grounded(Local(duty.Pad,ring.x*21.1f,0,-ring.z*21.1f)));
        }

        float heading=(agent.Passenger.Seat*57f+duty.Visit*137.5f)*Mathf.Deg2Rad;
        var direction=new Vector3(Mathf.Cos(heading),0,Mathf.Sin(heading));
        float range=(duty.Current==ArrivalTask.SurveyStorage?35f:24f)+(duty.Visit%4)*6f;
        duty.Target=Grounded(duty.Anchor+direction*range);
        if(duty.Pad!=null && duty.Current==ArrivalTask.SurveyStorage)
            duty.Target=Grounded(Local(duty.Pad,-15f-(agent.Passenger.Seat%3)*1.6f,0,40f+agent.Passenger.Seat*.8f));
        var equipment=StaffingEnabled && agent.Passenger.Person?.Profession==CrewProfession.Engineer?
            Find(BuildingKind.SolarStation):null;
        if(equipment!=null && duty.Current==ArrivalTask.CheckEquipment)
            duty.Target=Grounded(equipment.transform.position+direction*(equipment.Definition.footprintRadius+3f));
        else if(duty.Pad!=null && duty.Current==ArrivalTask.CheckEquipment)
            duty.Target=Grounded(Local(duty.Pad,-17f-(agent.Passenger.Seat%3)*1.6f,0,-13f-agent.Passenger.Seat*.8f));
    }

    static void FinishArrivalDuty(Agent agent,ArrivalDuty duty,float now)
    {
        agent.Route.Clear();
        agent.HasWork=false;
        if(agent.Sample!=null) agent.Sample.gameObject.SetActive(false);
        duty.Assigned=duty.Working=duty.OnApron=false;
        duty.NextPlan=now+.20f+(agent.Passenger.Seat%3)*.12f;
    }

    bool PrepareArrivalCrew(bool unloading)
    {
        if(!unloading)
        {
            bool leaving=delivery.State==LunarDelivery.Stage.Departure;
            float openness=leaving?1f-Mathf.SmoothStep(0,1,(delivery.Elapsed-.45f)/.90f):0f;
            float stairs=leaving?1f-Mathf.SmoothStep(0,1,delivery.Elapsed/.48f):0f;
            SetPassengerAccess(delivery.CrewManifest.Count>0?openness:0,delivery.CrewManifest.Count>0?stairs:0);
            return true;
        }
        if(delivery.CrewManifest.Count==0) return true;
        if(arrivalFlight!=delivery.Number)
        {
            arrivalFlight=delivery.Number;
            departedSeats=0;
        }

        float stepTime=delivery.Elapsed;
        float open=Mathf.SmoothStep(0,1,(stepTime-.65f)/1.1f);
        float extension=Mathf.SmoothStep(0,1,(stepTime-1.8f)/1.15f);
        SetPassengerAccess(open,extension);
        bool hatchClear=true;
        bool cargoCrewReady=false;
        foreach(var agent in arrivedCrew)
        {
            if(!agent.Disembarking)
            {
                if(agent.Passenger.Flight==delivery.Flight)
                {
                    cargoCrewReady=true;
                }
                continue;
            }
            if(agent.Route.Count>0) Step(agent,1.02f,true,false);
            if(agent.Route.Count>0)
                hatchClear&=rocket.root.InverseTransformPoint(agent.Model.Root.position).x<-3.75f;
            else
            {
                agent.Disembarking=false;
                agent.OnRamp=false;
                agent.Arrival.NextPlan=Time.time+.08f;
                cargoCrewReady=true;
            }
        }

        if(hatchClear && departedSeats<delivery.CrewManifest.Count && stepTime>=3.2f)
        {
            var passenger=delivery.CrewManifest[departedSeats++];
            var agent=new Agent
            {
                Model=models.Person(transform,true,(passenger.Seat-1)%3), Passenger=passenger,
                Disembarking=true, OnRamp=true,
                Arrival=new ArrivalDuty { Pad=launchPad, Anchor=launchPad.transform.position }
            };
            agent.Model.Root.SetPositionAndRotation(rocket.root.TransformPoint(new Vector3(-1.68f,5.74f,0)),
                launchPad.transform.rotation*Quaternion.Euler(0,-90,0));
            agent.Route.Enqueue(rocket.root.TransformPoint(new Vector3(-2.68f,5.74f,0)));
            for(int i=1;i<=18;i++)
            {
                float t=i/18f;
                agent.Route.Enqueue(rocket.root.TransformPoint(new Vector3(-2.68f-t*PassengerStairRun,5.74f*(1-t),0)));
            }
            int slot=passenger.Seat-1;
            agent.Arrival.Tasks.Enqueue(slot%3==1?ArrivalTask.SurveyStorage:
                slot%3==2?ArrivalTask.CheckEquipment:ArrivalTask.InspectPad);
            agent.Arrival.Tasks.Enqueue(ArrivalTask.CheckGear);
            agent.Arrival.Tasks.Enqueue(ArrivalTask.CollectSample);
            agent.Arrival.Tasks.Enqueue(ArrivalTask.SurveyTerrain);
            float x=-15.3f+(slot%3)*1.46f;
            float z=2.6f+(slot/3)*1.68f;
            agent.Route.Enqueue(Local(launchPad,-12.1f,.52f,z));
            agent.Route.Enqueue(Local(launchPad,x,.52f,z));
            arrivedCrew.Add(agent);
        }
        return cargoCrewReady;
    }

    void SetPassengerAccess(float open,float extension)
    {
        rocket.cabinHatch.localPosition=new Vector3(-.15f*open,3.19f*open,0);
        if(passengerStairs==null)
        {
            passengerStairs=LunarVehicleModels.Root(rocket.root,"Passenger egress stairs");
            passengerStairs.localPosition=new Vector3(-2.68f,5.73f,0);
            var mesh=new ExpeditionMesh(2);
            for(int i=0;i<18;i++)
                mesh.Box(0,new Vector3((-.17f-i*.34f)/LunarVehicleModels.RocketBeamScale,-i*.318f,0),new Vector3(.36f/LunarVehicleModels.RocketBeamScale,.14f,1.12f),Quaternion.identity);
            for(int side=-1;side<=1;side+=2)
            {
                float z=side*.56f;
                mesh.Tube(1,new Vector3(0,.86f,z),new Vector3(-PassengerStairRun,-4.87f,z),.046f,.046f,8);
                mesh.Tube(1,new Vector3(0,-.08f,z),new Vector3(-PassengerStairRun,-5.84f,z),.072f,.072f,8);
                for(int rail=0;rail<=6;rail++)
                {
                    float t=rail/6f;
                    Vector3 at=new Vector3(-PassengerStairRun*t,-5.73f*t,z);
                    mesh.Tube(1,at,at+Vector3.up*.86f,.047f,.047f,8);
                }
            }
            passengerStairs.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh.Build("Passenger stair assembly");
            passengerStairs.gameObject.AddComponent<ExpeditionMeshLifetime>();
            passengerStairs.gameObject.AddComponent<MeshRenderer>().sharedMaterials=new[]{
                deliveryMaterials("Cargo lift alloy",new Color(.26f,.34f,.38f)),
                deliveryMaterials("Passenger rail alloy",new Color(.53f,.57f,.61f))};
        }
        passengerStairs.localScale=new Vector3(Mathf.Max(.01f,extension),Mathf.Max(.01f,extension),1);
        passengerStairs.gameObject.SetActive(extension>.01f);
    }

    bool ChooseArrivalWorker(Agent candidate)
    {
        if(candidate==null || candidate.OnRamp || candidate.Disembarking || candidate.CarryingSample || WorkingCargo(candidate)) return false;
        return delivery.CrewManifest.Count==0 || candidate.Passenger!=null &&
            candidate.Passenger.Flight==delivery.Flight;
    }

    void ResetPassengerAccess()
    {
        freightStart=-1f;
        foreach(var person in arrivedCrew)
        {
            if(!person.Disembarking) continue;
            var at=person.Model.Root.position;
            var ground=Grounded(at+person.Model.Root.forward*2.1f);
            person.Route.Clear();
            person.Route.Enqueue(ground);
            person.Arrival.Target=ground;
            person.Arrival.Current=ArrivalTask.SurveyTerrain;
            person.Arrival.Assigned=person.Arrival.OnApron=person.Arrival.LeavingApron=true;
            person.Arrival.LastPosition=at;
            person.Arrival.ProgressAt=Time.time;
            person.OnRamp=false;
            person.Disembarking=false;
        }
    }
}
