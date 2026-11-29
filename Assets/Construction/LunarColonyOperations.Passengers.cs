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

    static string ArrivalAssignment(Agent agent) =>
        ((agent.Passenger.Seat-1)%3) switch
        {
            0=>"Проверяет грузовой люк",
            1=>"Готовит зону разгрузки",
            _=>"Осматривает оборудование корабля"
        };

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
                    if(!WorkingCargo(agent))
                    {
                        agent.HasWork=true;
                        agent.Task=agent.Passenger.Seat%3==2?0:2;
                        Animate(agent,0,true,false);
                    }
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
                cargoCrewReady=true;
            }
        }

        if(hatchClear && departedSeats<delivery.CrewManifest.Count && stepTime>=3.2f)
        {
            var passenger=delivery.CrewManifest[departedSeats++];
            var agent=new Agent
            {
                Model=models.Person(transform,true,(passenger.Seat-1)%3), Passenger=passenger,
                Disembarking=true, OnRamp=true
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
        if(candidate==null || candidate.OnRamp || candidate.Disembarking || WorkingCargo(candidate)) return false;
        return delivery.CrewManifest.Count==0 || candidate.Passenger!=null &&
            candidate.Passenger.Flight==delivery.Flight;
    }

    void ResetPassengerAccess()
    {
        freightStart=-1f;
        foreach(var person in arrivedCrew)
        {
            if(!person.Disembarking) continue;
            person.Model.Root.position=Grounded(person.Model.Root.position);
            person.Route.Clear();
            person.OnRamp=false;
            person.Disembarking=false;
        }
    }
}
