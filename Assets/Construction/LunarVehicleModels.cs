using System;
using System.Collections.Generic;
using UnityEngine;

internal sealed class LunarVehicleModels
{
    readonly Func<string,Color,Material> materials;
    internal LunarVehicleModels(Func<string,Color,Material> materials) => this.materials = materials;

    internal sealed class Model
    {
        internal Transform Root;
        internal Transform[] Joints;
        internal Transform Steering;
        internal Transform[] Secondary, TurnPivots;
        internal Transform Tool, JawLeft, JawRight, Head;
        internal Transform HydraulicCylinder, HydraulicRod, HydraulicBase, HydraulicTip;
    }

    internal const float PersonScale=1.30f, RoverScale=2.625f;

    internal Model Person(Transform parent, bool suited, int index, bool robot=false)
    {
        Material fabric = Mat(suited ? "Suit fabric" : "Crew uniform " + index,
            suited ? new Color(.83f,.82f,.75f) : index == 0 ? new Color(.20f,.49f,.63f) : index == 1 ? new Color(.58f,.29f,.16f) : new Color(.36f,.45f,.35f));
        Material boot = Mat("Personnel joints",new Color(.13f,.16f,.19f));
        Material trim = Mat("Suit orange",new Color(.88f,.37f,.095f));
        Material face = Mat("Crew face " + index,index == 0 ? new Color(.63f,.43f,.32f) : index == 1 ? new Color(.42f,.28f,.22f) : new Color(.72f,.53f,.40f));
        if(robot) fabric=Mat("Construction robot ceramic",new Color(.41f,.49f,.54f));
        Transform root = Root(parent,robot?"Строительный робот":suited ? "Астронавт" : "Житель базы");
        root.localScale=Vector3.one*PersonScale;
        Transform body = Root(root,"Animated body");
        Part(body,PrimitiveType.Capsule,new Vector3(0,1.20f,0),new Vector3(suited?.55f:.45f,.325f,suited?.33f:.24f),fabric);
        Part(body,PrimitiveType.Cube,new Vector3(0,1.02f,0),new Vector3(.375f,.18f,.26f),fabric);
        Transform head=Root(body,"Helmet and head");
        head.localPosition=new Vector3(0,suited?1.67f:1.635f,0);
        Part(head,robot?PrimitiveType.Cube:PrimitiveType.Sphere,Vector3.zero,suited?new Vector3(.363f,.366f,.379f):new Vector3(.204f,.231f,.223f),suited?fabric:face);
        Part(head,robot?PrimitiveType.Cube:PrimitiveType.Sphere,new Vector3(0,.016f,.118f),new Vector3(.319f,.259f,.212f),
            suited?Mat("Visor gold",new Color(.38f,.25f,.12f)):face).gameObject.SetActive(suited);
        if (!suited)
        {
            Part(head,PrimitiveType.Sphere,new Vector3(0,.081f,-.025f),new Vector3(.207f,.115f,.227f),boot);
            for(int side=-1;side<=1;side+=2)
                Part(head,PrimitiveType.Sphere,new Vector3(side*.047f,.018f,.107f),new Vector3(.028f,.017f,.014f),boot);
        }
        else
        {
            Part(head,PrimitiveType.Cylinder,new Vector3(0,-.13f,0),new Vector3(.305f,.045f,.306f),boot);
            Part(head,PrimitiveType.Cube,new Vector3(.17f,.031f,.01f),new Vector3(.083f,.10f,.13f),trim);
        }
        Part(body,PrimitiveType.Capsule,new Vector3(0,1.51f,0),new Vector3(.155f,.11f,.16f),suited?boot:face);
        if (suited)
        {
            if(!robot)
                Part(body,PrimitiveType.Cube,new Vector3(-.20f,1.405f,.145f),new Vector3(.115f,.065f,.018f),FlagMaterial());
            Part(body,PrimitiveType.Cube,new Vector3(0,1.26f,-.239f),new Vector3(.41f,.56f,.25f),fabric);
            Part(body,PrimitiveType.Cylinder,new Vector3(.215f,1.22f,-.26f),new Vector3(.113f,.23f,.113f),boot);
            Part(body,PrimitiveType.Cylinder,new Vector3(-.215f,1.22f,-.26f),new Vector3(.113f,.23f,.113f),boot);
            Part(body,PrimitiveType.Capsule,new Vector3(.149f,1.30f,.12f),new Vector3(.054f,.18f,.062f),boot,
                Quaternion.Euler(0,0,-22));
            Part(body,PrimitiveType.Cube,new Vector3(.02f,1.41f,-.381f),new Vector3(.16f,.12f,.09f),trim);
            Part(body,PrimitiveType.Cube,new Vector3(0,1.28f,.185f),new Vector3(.23f,.22f,.10f),boot);
            Part(body,PrimitiveType.Cube,new Vector3(0,1.33f,.242f),new Vector3(.15f,.05f,.016f),trim);
        }
        var joints = new Transform[4];
        var limbs = new Transform[4];
        for (int i=0;i<4;i++)
        {
            bool arm=i>=2;
            float side=i%2==0?-1f:1f;
            var joint=joints[i]=Root(body,arm?"Shoulder":"Hip");
            joint.localPosition=new Vector3(side*(arm?.29f:.12f),arm?1.41f:.925f,0);
            float length=arm?.274f:.417f;
            Part(joint,PrimitiveType.Capsule,new Vector3(0,-length*.48f,0),
                new Vector3(arm?.151f:.195f,length*.58f,arm?.158f:.205f),fabric);
            var bend=limbs[i]=Root(joint,arm?"Elbow":"Knee");
            bend.localPosition=Vector3.down*length;
            Part(bend,PrimitiveType.Sphere,Vector3.zero,Vector3.one*(arm?.145f:.163f),boot);
            Part(bend,PrimitiveType.Capsule,new Vector3(0,-length*.43f,.013f),
                new Vector3(arm?.126f:.161f,length*.55f,arm?.139f:.177f),fabric);
            Part(bend,PrimitiveType.Sphere,new Vector3(0,-length,arm?.012f:.066f),
                arm?new Vector3(.13f,.14f,.15f):new Vector3(.19f,.142f,.295f),arm&&!suited?face:boot);
            if (suited) Part(joint,PrimitiveType.Cube,new Vector3(0,-length*.78f,.086f),
                new Vector3(.13f,.078f,.063f),trim);
        }
        return new Model { Root=root,Joints=joints,Secondary=limbs,Steering=body,Head=head };
    }

    internal Model Rover(Transform parent)
    {
        var root=Root(parent,"Исследовательский луноход VIPER");
        root.localScale=Vector3.one*RoverScale;
        Material chassis=Mat("Rover alloy",new Color(.69f,.72f,.73f));
        Material dark=Mat("Rover structure",new Color(.14f,.17f,.20f));
        Material tread=Mat("Rover tread",new Color(.075f,.09f,.102f));
        Material blue=Mat("Rover photovoltaic cells",new Color(.11f,.25f,.44f));
        Material orange=Mat("Rover navy",new Color(.12f,.23f,.36f));
        Part(root,PrimitiveType.Cube,new Vector3(0,.67f,0),new Vector3(2.19f,.39f,3.03f),dark);
        Part(root,PrimitiveType.Cube,new Vector3(0,.96f,.16f),new Vector3(1.87f,.52f,2.64f),chassis);
        Part(root,PrimitiveType.Cube,new Vector3(0,1.05f,1.49f),new Vector3(1.57f,.25f,.29f),orange);
        Part(root,PrimitiveType.Cylinder,new Vector3(-.33f,1.50f,.77f),new Vector3(.14f,.44f,.14f),chassis);
        Part(root,PrimitiveType.Cube,new Vector3(-.33f,1.99f,.84f),new Vector3(.52f,.24f,.31f),dark);
        Part(root,PrimitiveType.Sphere,new Vector3(-.33f,1.99f,1.00f),Vector3.one*.15f,blue);
        for(int side=-1;side<=1;side+=2)
        {
            Part(root,PrimitiveType.Cylinder,new Vector3(-.33f+side*.158f,2.005f,1.02f),new Vector3(.105f,.075f,.105f),dark,Quaternion.Euler(90,0,0));
            Part(root,PrimitiveType.Cube,new Vector3(side*.81f,1.01f,1.37f),new Vector3(.26f,.22f,.29f),chassis);
        }
        Part(root,PrimitiveType.Cylinder,new Vector3(.55f,1.58f,-.83f),new Vector3(.04f,.55f,.04f),chassis);
        Part(root,PrimitiveType.Sphere,new Vector3(.55f,2.16f,-.83f),Vector3.one*.15f,orange);
        var solarDeck=new ExpeditionMesh(1);
        for (int row=0;row<6;row++)
        for (int col=0;col<4;col++)
            solarDeck.Box(0,new Vector3((col-1.5f)*.39f,1.27f,-.83f+.23f*row),
                new Vector3(.374f,.043f,.216f),Quaternion.identity);
        MeshPart(root,solarDeck.Build("Photovoltaic deck"),new[]{blue});
        Material light=Mat("Rover lamp ceramic",new Color(.72f,.88f,.96f));
        Material alloy=Mat("Rover brushed components",new Color(.42f,.46f,.50f));
        for(int side=-1;side<=1;side+=2)
        {
            Part(root,PrimitiveType.Cube,new Vector3(side*.62f,1.12f,1.61f),new Vector3(.37f,.16f,.16f),light);
            Part(root,PrimitiveType.Cube,new Vector3(side*.98f,1.08f,-.93f),new Vector3(.34f,.45f,.7f),orange);
            Part(root,PrimitiveType.Cylinder,new Vector3(side*.91f,1.27f,.39f),new Vector3(.17f,.44f,.17f),alloy,Quaternion.Euler(90,0,0));
        }
        var wheels=new Transform[4];
        var wheelMesh=new Mesh[2];
        var wheelPalette=new[]{tread,chassis,alloy};
        var steering=new Transform[4];
        for(int i=0;i<wheels.Length;i++)
        {
            float side=i<2?-1f:1f, z=(i%2-.5f)*2.10f;
            var axle=steering[i]=Root(root,"Suspension and steering");
            axle.localPosition=new Vector3(side*1.16f,.45f,z);
            var joint=wheels[i]=Root(axle,"Wheel rotation");
            bool first=i%2==0;
            if(first) wheelMesh[i/2]=BuildWheel(side);
            MeshPart(joint,wheelMesh[i/2],wheelPalette,first);
            Part(root,PrimitiveType.Cube,new Vector3(side*.91f,.59f,z),new Vector3(.65f,.124f,.16f),orange,
                Quaternion.Euler(0,0,side*-22f));
            Part(root,PrimitiveType.Cylinder,new Vector3(side*1.01f,.64f,z),new Vector3(.087f,.196f,.087f),alloy,
                Quaternion.Euler(0,0,side*23f));
        }
        for(int side=-1;side<=1;side+=2)
        {
            Part(root,PrimitiveType.Cube,new Vector3(side*.98f,1.063f,.34f),new Vector3(.18f,.28f,1.33f),dark);
            Part(root,PrimitiveType.Cube,new Vector3(side*.98f,1.26f,.34f),new Vector3(.26f,.12f,1.22f),chassis);
        }
        Mesh BuildWheel(float side)
        {
            var wheel=new ExpeditionMesh(3);
            wheel.Tube(0,Vector3.left*.215f,Vector3.right*.215f,.429f,.429f,20);
            wheel.Tube(1,Vector3.right*side*.215f,Vector3.right*side*.246f,.318f,.282f,14);
            for(int segment=0;segment<20;segment++)
            {
                Vector3 a=Quaternion.Euler(segment*18f,0,0)*Vector3.up*.43f;
                Vector3 b=Quaternion.Euler((segment+1)*18f,0,0)*Vector3.up*.43f;
                Vector3 outer=Vector3.right*.215f;
                wheel.Face(0,outer,a+outer,b+outer);
                wheel.Face(0,-outer,b-outer,a-outer);
            }
            for(int lug=0;lug<12;lug++)
            {
                Quaternion angle=Quaternion.Euler(lug*30f,0,0);
                wheel.Box(0,angle*new Vector3(0,.435f,0),new Vector3(.44f,.048f,.10f),angle);
                if(lug%2==0) wheel.Box(2,angle*new Vector3(side*.237f,.16f,0),new Vector3(.035f,.26f,.064f),angle);
            }
            return wheel.Build("Heavy lunar wheel");
        }
        Transform basePivot=Root(root,"Manipulator yaw");
        basePivot.localPosition=new Vector3(.21f,1.03f,1.45f);
        Part(basePivot,PrimitiveType.Cylinder,Vector3.zero,new Vector3(.34f,.17f,.34f),alloy);
        Transform shoulder=Root(basePivot,"Manipulator shoulder");
        shoulder.localPosition=Vector3.up*.09f;
        Part(shoulder,PrimitiveType.Cube,new Vector3(0,0,.32f),new Vector3(.265f,.203f,.66f),orange);
        Transform elbow=Root(shoulder,"Manipulator elbow");
        elbow.localPosition=new Vector3(0,0,.64f);
        Part(elbow,PrimitiveType.Cylinder,Vector3.zero,new Vector3(.22f,.13f,.22f),dark,Quaternion.Euler(0,0,90));
        Part(elbow,PrimitiveType.Cube,new Vector3(0,0,.258f),new Vector3(.17f,.16f,.51f),chassis);
        Transform claw=Root(elbow,"Gripper");
        claw.localPosition=new Vector3(0,0,.57f);
        Part(claw,PrimitiveType.Cube,Vector3.zero,new Vector3(.61f,.25f,.34f),alloy);
        Part(claw,PrimitiveType.Cylinder,new Vector3(0,.012f,.075f),new Vector3(.24f,.24f,.24f),dark,Quaternion.Euler(0,0,90));
        Transform hydraulicBase=Root(basePivot,"Hydraulic base pin");
        hydraulicBase.localPosition=new Vector3(.155f,.12f,-.19f);
        Transform hydraulicTip=Root(shoulder,"Hydraulic arm pin");
        hydraulicTip.localPosition=new Vector3(.155f,-.08f,.46f);
        Transform cylinder=Part(root,PrimitiveType.Cylinder,Vector3.zero,new Vector3(.14f,.3f,.14f),dark);
        Transform rod=Part(root,PrimitiveType.Cylinder,Vector3.zero,new Vector3(.075f,.3f,.075f),chassis);
        Transform left=Finger(-1), right=Finger(1);
        return new Model{Root=root,Joints=wheels,TurnPivots=steering,Secondary=new[]{basePivot,shoulder,elbow},
            Tool=claw,JawLeft=left,JawRight=right,HydraulicBase=hydraulicBase,HydraulicTip=hydraulicTip,
            HydraulicCylinder=cylinder,HydraulicRod=rod};

        Transform Finger(float side)
        {
            Transform finger=Root(claw,"Claw jaw");
            finger.localPosition=new Vector3(side*.265f,0,.04f);
            var jaw=new ExpeditionMesh(3);
            jaw.Box(0,new Vector3(side*.031f,0,.155f),new Vector3(.196f,.224f,.52f),Quaternion.Euler(0,side*11f,0));
            jaw.Box(1,new Vector3(-side*.045f,0,.398f),new Vector3(.30f,.204f,.24f),Quaternion.Euler(0,-side*30f,0));
            for(int tooth=0;tooth<3;tooth++)
                jaw.Box(2,new Vector3(-side*(.08f+tooth*.035f),0,.266f+tooth*.078f),
                    new Vector3(.126f,.14f,.045f),Quaternion.identity);
            MeshPart(finger,jaw.Build("Forged sample jaw"),new[]{alloy,dark,chassis});
            return finger;
        }
    }

    internal const float RocketBeamScale=2.2f;

    internal (Transform root, Transform exhaust, Light glow, Transform[] legs, Transform cabinHatch) Rocket(Transform parent,bool compact=false)
    {
        Transform root=Root(parent,compact?"Falcon 9 · экспедиционный корабль":"Starship · транспортный корабль");
        root.localScale=compact?new Vector3(1.48f,.58f,1.48f):new Vector3(RocketBeamScale,1,RocketBeamScale);
        Material white=Mat("Rocket ceramic",new Color(.86f,.88f,.88f));
        Material graphite=Mat("Rocket bands",new Color(.072f,.084f,.105f));
        Material marking=Mat("Rocket identification",new Color(.32f,.43f,.52f));
        Material glazing=Mat("Cockpit obsidian glass",new Color(.066f,.12f,.19f));
        glazing.SetFloat("_Smoothness",.76f);
        Material nickel=Mat("Engine nickel alloy",new Color(.51f,.55f,.58f));
        nickel.SetFloat("_Metallic",.62f);
        var hull=new ExpeditionMesh(5);
        int sides=compact?64:32;
        var rings=compact?new (float y,float r,int finish)[]
        {
            (2.18f,1.92f,4),(2.77f,2.50f,4),(3.33f,2.54f,1),(4.38f,2.54f,1),
            (4.44f,2.51f,4),(5.70f,2.50f,0),(8.86f,2.50f,0),(9.18f,2.49f,1),
            (10.04f,2.48f,0),(12.95f,2.46f,0),(14.84f,2.44f,0),(15.37f,2.43f,1),
            (15.93f,2.41f,0),(16.22f,2.39f,0),(17.45f,2.25f,0),(18.62f,1.93f,0),
            (19.76f,1.41f,0),(20.74f,.72f,0),(21.41f,.012f,0)
        }:new (float y,float r,int finish)[]
        {
            (2.18f,2.22f,4),(2.77f,2.50f,4),(3.33f,2.54f,1),(4.38f,2.54f,1),
            (4.44f,2.51f,4),(5.70f,2.51f,0),(8.86f,2.50f,0),(9.18f,2.50f,1),
            (14.17f,2.48f,0),(15.40f,2.47f,1),(17.34f,2.43f,0),(20.48f,2.38f,0),
            (21.38f,2.25f,0),(22.31f,1.98f,1),(23.54f,1.62f,0),(24.74f,1.12f,0),
            (25.82f,.61f,0),(26.57f,.24f,0),(26.84f,.014f,0)
        };
        for(int j=1;j<rings.Length;j++)
        for(int i=0;i<sides;i++)
        {
            int bay=i/(sides/32);
            if((j==3 || j==4) && bay>=6 && bay<10) continue;
            if(j==6 && bay>=14 && bay<18) continue;
            bool window=compact?j==13 && (bay is 5 or 7 or 9 or 11 or 21 or 23 or 25 or 27):
                j==13 && (bay is 5 or 7 or 9 or 11);
            int material=window?3:rings[j].finish;
            hull.SmoothQuad(material,R(j-1,i),R(j,i),R(j,i+1),R(j-1,i+1),
                N(j-1,i),N(j,i),N(j,i+1),N(j-1,i+1));
        }
        for(int i=0;i<sides;i++) hull.Face(1,Vector3.up*rings[0].y,R(0,i),R(0,i+1));
        // Preserve the bay openings and their moving doors, then blend into the slimmer upper shell.
        float BeamAt(float y) => compact?Mathf.Lerp(1f,.88f,Mathf.SmoothStep(0f,1f,(y-8.86f)/3.1f)):1f;
        Vector3 R(int j,int i)
        {
            float angle=i*Mathf.PI*2f/sides;
            float radius=rings[j].r*BeamAt(rings[j].y);
            return new Vector3(radius*Mathf.Cos(angle),rings[j].y,radius*Mathf.Sin(angle));
        }
        Vector3 N(int j,int i)
        {
            var near=rings[Mathf.Max(0,j-1)];
            var far=rings[Mathf.Min(j+1,rings.Length-1)];
            float angle=i*Mathf.PI*2f/sides;
            return new Vector3(Mathf.Cos(angle),-(far.r*BeamAt(far.y)-near.r*BeamAt(near.y))/(far.y-near.y),Mathf.Sin(angle)).normalized;
        }
        // Pressurised freight recess behind the curved hatch; the lift meets this floor.
        hull.Box(1,new Vector3(0,3.56f,1.16f),new Vector3(1.96f,1.60f,.10f),Quaternion.identity);
        hull.Box(4,new Vector3(0,2.73f,1.85f),new Vector3(1.96f,.12f,1.40f),Quaternion.identity);
        hull.Box(4,new Vector3(0,4.41f,1.85f),new Vector3(1.96f,.12f,1.40f),Quaternion.identity);
        for(int side=-1;side<=1;side+=2)
            hull.Box(4,new Vector3(side*.98f,3.56f,1.85f),new Vector3(.11f,1.66f,1.38f),Quaternion.identity);
        for(int rail=0;rail<4;rail++)
        {
            Quaternion turn=Quaternion.Euler(0,45f+rail*90f,0);
            hull.Box(1,turn*new Vector3(0f,6.34f,2.47f),new Vector3(.43f,4.06f,.15f),turn);
            for(int clip=0;clip<8;clip++)
                hull.Box(4,turn*new Vector3(0f,4.72f+clip*.466f,2.572f),new Vector3(.48f,.085f,.11f),turn);
            hull.Box(2,turn*new Vector3(0f,10.52f,(compact?2.482f*BeamAt(10.52f):2.508f)),new Vector3(1.15f,.18f,.044f),turn);
        }

        if(compact)
        {
            // Circumferential seams between the stacked white shell panels.
            foreach(int ring in new[]{9,10,13})
            for(int sector=0;sector<sides;sector++)
            {
                Vector3 a=R(ring,sector), b=R(ring,sector+1);
                a.x*=1.003f; a.z*=1.003f;
                b.x*=1.003f; b.z*=1.003f;
                hull.Tube(4,a,b,.014f,.014f,5);
            }
            for(int i=0;i<4;i++)
            {
                Quaternion bearing=Quaternion.Euler(0,45f+i*90f,0);
                hull.Box(4,bearing*new Vector3(0,2.95f,2.48f),new Vector3(.92f,1.35f,.63f),bearing);
                hull.Tube(2,bearing*new Vector3(0,3.24f,2.84f),bearing*new Vector3(0,4.09f,2.65f),.11f,.12f,10);
            }
        }
        Transform cabinHatch=Root(root,"Passenger hatch");
        var door=new ExpeditionMesh(3);
        for(int sector=14;sector<18;sector++)
        {
            Vector3 Rim(int i,float y)
            {
                float angle=i*Mathf.PI/16f;
                return new Vector3(Mathf.Cos(angle)*2.52f,y,Mathf.Sin(angle)*2.52f);
            }
            door.Quad(0,Rim(sector,5.70f),Rim(sector,8.86f),Rim(sector+1,8.86f),Rim(sector+1,5.70f));
        }
        door.Box(1,new Vector3(-2.534f,6.86f,.33f),new Vector3(.12f,.16f,.35f),Quaternion.identity);
        MeshPart(cabinHatch,door.Build("Passenger hatch ceramic"),new[]{white,graphite,nickel});
        // Dark recessed walls keep the opened cabin from exposing the reverse side of the hull.
        hull.Box(1,new Vector3(-1.11f,7.28f,0),new Vector3(.12f,3.16f,1.96f),Quaternion.identity);
        hull.Box(4,new Vector3(-1.76f,5.69f,0),new Vector3(1.44f,.12f,1.96f),Quaternion.identity);
        Transform exhaust=Root(root,"Engine flame core");
        var flame=Mat("Rocket flame amber",new Color(.91f,.36f,.10f));
        var core=Mat("Rocket flame core",new Color(.94f,.68f,.39f));
        flame.EnableKeyword("_EMISSION");
        core.EnableKeyword("_EMISSION");
        flame.SetColor("_EmissionColor",new Color(.77f,.24f,.055f));
        core.SetColor("_EmissionColor",new Color(.90f,.54f,.25f));
        var blue=Mat("Rocket plume blue",new Color(.30f,.55f,.87f));
        blue.EnableKeyword("_EMISSION");
        blue.SetColor("_EmissionColor",new Color(.25f,.46f,.79f));
        core.SetColor("_EmissionColor",new Color(.95f,.85f,.70f));
        for(int i=0;i<5;i++)
        {
            Quaternion bearing=Quaternion.Euler(0,i*90f,0);
            Vector3 bell=i==4?Vector3.zero:bearing*new Vector3(.88f,0f,.88f);
            float size=i==4?1.24f:1f;
            hull.Tube(4,bell+Vector3.up*2.25f,bell+Vector3.up*1.42f,.37f*size,.41f*size,16);
            hull.Tube(4,bell+Vector3.up*1.42f,bell+Vector3.up*.74f,.41f*size,.63f*size,16);
            hull.Tube(1,bell+Vector3.up*.74f,bell+Vector3.up*1.70f,.58f*size,.23f*size,16);
            for(int rib=0;rib<3;rib++)
            {
                float y=.78f+rib*.19f,r=(.649f-rib*.05f)*size;
                hull.Tube(4,bell+Vector3.up*y,bell+Vector3.up*(y+.045f),r,r,16);
            }
            if(compact)
            {
                for(int line=0;line<3;line++)
                {
                    float angle=line*Mathf.PI*2f/3f;
                    var radial=new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle))*size;
                    hull.Tube(4,bell+radial*.56f+Vector3.up*1.02f,
                        bell+radial*.43f+Vector3.up*1.91f,.037f,.043f,6);
                }
                hull.Tube(2,bell+Vector3.up*1.88f,bell+Vector3.up*2.03f,.45f*size,.45f*size,12);
            }
            Transform jet=Root(exhaust,"Nozzle exhaust");
            jet.localPosition=bell+Vector3.up*.68f;
            var plumes=new ExpeditionMesh(3);
            Vector3 At(float depth)=>Vector3.down*(depth*size);
            plumes.Tube(1,At(0f),At(.95f),.33f*size,.42f*size,12);
            plumes.Tube(2,At(.93f),At(2.48f),.42f*size,.65f*size,12);
            plumes.Tube(0,At(2.46f),At(4.35f),.65f*size,.54f*size,12);
            plumes.Tube(0,At(4.33f),At(6.65f),.54f*size,.035f,12);
            MeshPart(jet,plumes.Build("Vacuum exhaust plume"),new[]{flame,core,blue});
        }
        var legs=new Transform[4];
        for(int i=0;i<legs.Length;i++)
        {
            Quaternion turn=Quaternion.Euler(0,45f+i*90f,0);
            Transform mount=Root(root,"Landing gear hinge");
            mount.localRotation=turn;
            mount.localPosition=turn*new Vector3(0,3.24f,2.32f);
            Transform leg=legs[i]=Root(mount,"Retractable landing leg");
            var strut=new ExpeditionMesh(3);
            Vector3 foot=new Vector3(0,-3.02f,compact?3.45f:2.67f);
            Vector3 pivot=Vector3.zero, joint=Vector3.Lerp(pivot,foot,.53f);
            strut.Tube(0,pivot,joint,.27f,.23f,12);
            strut.Tube(2,joint,foot+Vector3.up*.28f,.139f,.153f,12);
            strut.Tube(1,joint-Vector3.down*.05f,joint+Vector3.down*.15f,.251f,.223f,12);
            strut.Tube(2,new Vector3(0,-.07f,.55f),foot+new Vector3(0,.55f,-.28f),.123f,.090f);
            strut.Tube(1,Vector3.left*.39f,Vector3.right*.39f,.26f,.26f,12);
            strut.Tube(2,Vector3.left*.43f,Vector3.left*.32f,.148f,.148f,12);
            strut.Tube(2,Vector3.right*.32f,Vector3.right*.43f,.148f,.148f,12);
            strut.Box(1,foot,new Vector3(compact?2.14f:1.56f,.44f,compact?1.84f:1.32f),Quaternion.identity);
            if(compact)
            {
                for(int track=-1;track<=1;track++)
                    strut.Box(2,foot+new Vector3(track*.58f,-.14f,0),new Vector3(.25f,.17f,1.64f),Quaternion.identity);
                strut.Tube(2,joint+new Vector3(.18f,-.1f,.08f),foot+new Vector3(.51f,.33f,-.11f),.095f,.08f,10);
                strut.Tube(2,joint+new Vector3(-.18f,-.1f,.08f),foot+new Vector3(-.51f,.33f,-.11f),.095f,.08f,10);
            }
            strut.Box(2,foot+Vector3.up*.23f,new Vector3(1.38f,.11f,1.08f),Quaternion.identity);
            strut.Box(1,foot+Vector3.up*.31f,new Vector3(.52f,.14f,.59f),Quaternion.identity);
            MeshPart(leg,strut.Build("Damper and landing foot"),new[]{white,graphite,nickel});
        }
        Part(root,PrimitiveType.Cube,new Vector3(0,12.2f,compact?2.484f*BeamAt(12.2f):2.495f),new Vector3(compact?.84f:.55f,compact?.39f:.28f,.023f),FlagMaterial());
        MeshPart(root,hull.Build("Rocket body and engine assembly"),new[]{white,graphite,marking,glazing,nickel});
        // Match the tapered shell at both edges of the lettering, above the cargo and passenger doors.
        RocketNameplate(root,compact,compact?2.470f*BeamAt(13.20f):2.477f,compact?2.464f*BeamAt(14.20f):2.463f,compact?13.20f:15.72f);
        Light glow=exhaust.gameObject.AddComponent<Light>();
        glow.color=new Color(1f,.58f,.26f);
        glow.range=12f;
        glow.intensity=5.4f;
        glow.shadows=LightShadows.None;
        return (root,exhaust,glow,legs,cabinHatch);
    }

    void RocketNameplate(Transform root,bool compact,float bottomRadius,float topRadius,float level)
    {
        string label=compact?"FalconName":"StarshipName";
        var material=Mat(label,Color.white);
        material.SetTexture("_BaseMap",Resources.Load<Texture2D>("Sideport/"+label));
        material.SetFloat("_AlphaClip",1f);
        material.SetFloat("_Cutoff",.45f);
        material.EnableKeyword("_ALPHATEST_ON");

        const int sections=24;
        var vertices=new List<Vector3>();
        var uv=new List<Vector2>();
        var triangles=new List<int>();
        var normals=new List<Vector3>();
        for(int i=0;i<=sections;i++)
        {
            float t=i/(float)sections, angle=(t-.5f)*1.61f;
            float x=Mathf.Sin(angle), z=Mathf.Cos(angle);
            vertices.Add(new Vector3(x*bottomRadius,level,z*bottomRadius));
            vertices.Add(new Vector3(x*topRadius,level+1.02f,z*topRadius));
            var normal=new Vector3(x,(bottomRadius-topRadius)/1.02f,z).normalized;
            normals.Add(normal); normals.Add(normal);
            // Project the lettering onto the curved panel without compressing its outer characters.
            float u=.5f+x/(2f*Mathf.Sin(.805f));
            uv.Add(new Vector2(u,0)); uv.Add(new Vector2(u,1));
            if(i==sections) continue;
            int j=2*i;
            triangles.Add(j); triangles.Add(j+2); triangles.Add(j+1);
            triangles.Add(j+1); triangles.Add(j+2); triangles.Add(j+3);
        }
        var mesh=new Mesh{name=compact?"Falcon 9 hull lettering":"Starship hull lettering"};
        mesh.SetVertices(vertices);
        mesh.SetUVs(0,uv);
        mesh.SetTriangles(triangles,0);
        mesh.normals=normals.ToArray();
        mesh.RecalculateBounds();
        MeshPart(root,mesh,new[]{material});
    }

    static void MeshPart(Transform root,Mesh data,Material[] palette,bool ownsMesh=true)
    {
        var part=new GameObject(data.name,typeof(MeshFilter),typeof(MeshRenderer));
        if(ownsMesh) part.AddComponent<ExpeditionMeshLifetime>();
        part.transform.SetParent(root,false);
        part.GetComponent<MeshFilter>().sharedMesh=data;
        part.GetComponent<MeshRenderer>().sharedMaterials=palette;
    }

    internal Transform Sample(Transform parent)
    {
        Transform sample=Part(parent,PrimitiveType.Cube,new Vector3(0,-.035f,.435f),
            new Vector3(.243f,.168f,.213f),Mat("Survey basalt",new Color(.33f,.29f,.25f)),Quaternion.Euler(21,36,12));
        sample.gameObject.SetActive(false);
        return sample;
    }

    internal GameObject GroundFlagTemplate(Transform parent)
    {
        var flag=Root(parent,"National flag template");
        var metal=Mat("Flagpole alloy",new Color(.68f,.72f,.75f));
        var fabric=FlagMaterial();
        var support=new ExpeditionMesh(1);
        support.Tube(0,Vector3.down*.24f,Vector3.up*.14f,.075f,.071f,12);
        support.Tube(0,Vector3.down*.24f,Vector3.up*2.62f,.033f,.033f,12);
        support.Tube(0,Vector3.up*2.49f,new Vector3(1.62f,2.49f,0),.023f,.022f,10);
        var mesh=flag.gameObject.AddComponent<MeshFilter>();
        mesh.sharedMesh=support.Build("Stationary flagpole with horizontal bar");
        flag.gameObject.AddComponent<MeshRenderer>().sharedMaterials=new[]{metal};

        var vertices=new List<Vector3>();
        var uv=new List<Vector2>();
        var triangles=new List<int>();
        const int columns=20, rows=8;
        const float width=1.56f, height=width/1.9f;
        for(int side=0;side<2;side++)
        {
            int offset=vertices.Count;
            for(int y=0;y<=rows;y++)
            for(int x=0;x<=columns;x++)
            {
                float u=x/(float)columns, v=y/(float)rows;
                float fold=.026f*Mathf.Sin(u*19f)*Mathf.Sin(u*Mathf.PI*.85f)*(1f-v);
                vertices.Add(new Vector3(.04f+width*u,2.49f-height*(1f-v),fold));
                uv.Add(new Vector2(u,v));
                if(x==columns || y==rows) continue;
                int a=offset+y*(columns+1)+x, b=a+columns+1;
                triangles.Add(a); triangles.Add(side==0?a+1:b); triangles.Add(side==0?b:a+1);
                triangles.Add(a+1); triangles.Add(side==0?b+1:b); triangles.Add(side==0?b:b+1);
            }
        }
        var cloth=new Mesh{name="Fixed flag cloth"};
        cloth.SetVertices(vertices);
        cloth.SetUVs(0,uv);
        cloth.SetTriangles(triangles,0);
        cloth.RecalculateNormals();
        cloth.RecalculateBounds();
        MeshPart(flag,cloth,new[]{fabric},false);
        var select=flag.gameObject.AddComponent<BoxCollider>();
        select.center=new Vector3(.65f,1.32f,0);
        select.size=new Vector3(1.78f,2.62f,.35f);
        flag.gameObject.SetActive(false);
        return flag.gameObject;
    }

    Material FlagMaterial()
    {
        var material=Mat("United States flag",Color.white);
        material.SetTexture("_BaseMap",Resources.Load<Texture2D>("Sideport/UsFlag"));
        return material;
    }

    Material Mat(string name,Color color) => materials(name,color);
    internal static Transform Root(Transform parent,string name)
    {
        Transform root=new GameObject(name).transform;
        root.SetParent(parent,false);
        return root;
    }

    static Transform Part(Transform parent,PrimitiveType type,Vector3 position,Vector3 scale,Material material,
        Quaternion rotation=default)
    {
        GameObject part=GameObject.CreatePrimitive(type);
        Transform tr=part.transform;
        tr.SetParent(parent,false);
        tr.localPosition=position;
        tr.localRotation=rotation==default?Quaternion.identity:rotation;
        tr.localScale=scale;
        part.GetComponent<Renderer>().sharedMaterial=material;
        Collider collider=part.GetComponent<Collider>();
        collider.enabled=false;
        UnityEngine.Object.Destroy(collider);
        return tr;
    }
}
