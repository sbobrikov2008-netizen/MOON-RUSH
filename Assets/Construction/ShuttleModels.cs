using System;
using UnityEngine;

internal static class ShuttleModels
{
    internal const float MainGearZ=-3.9f;
    internal static GameObject Airport(Transform parent,Func<string,Color,Material> material)
    {
        var root=new GameObject("Lunar Airport",typeof(MeshFilter),typeof(MeshRenderer),typeof(BoxCollider));
        root.transform.SetParent(parent,false);
        const float half=ShuttleConfiguration.RunwayLength*.5f;
        const float edge=ShuttleConfiguration.RunwayWidth*.5f;
        const float hangarHalf=ShuttleConfiguration.HangarWidth*.5f;
        const float parking=ShuttleConfiguration.ParkingZ;
        const float hangarDepth=ShuttleConfiguration.HangarLength;
        const float roof=11.4f;
        var mesh=new ExpeditionMesh(5);
        void Box(int surface,float x,float y,float z,float w,float h,float d) =>
            mesh.Box(surface,new Vector3(x,y,z),new Vector3(w,h,d),Quaternion.identity);
        Box(0,0,.25f,0,edge*2,.50f,half*2);
        Box(0,0,.25f,parking,hangarHalf*2,.50f,hangarDepth);
        for(float z=-half+6;z<half-4;z+=7) Box(1,0,.512f,z,.26f,.02f,3.5f);
        foreach(int side in new[]{-1,1})
        {
            Box(1,side*(edge-1.4f),.51f,0,.15f,.02f,half*2-2);
            for(float z=-half+3;z<half;z+=6)
                Box(3,side*(edge-.55f),.57f,z,.27f,.12f,.40f);
            for(int mark=0;mark<4;mark++)
                Box(1,side*(2.5f+mark*2.1f),.51f,-half+2.8f,.62f,.02f,3.5f);

            Box(2,side*(hangarHalf-.32f),5.8f,parking,.64f,10.6f,hangarDepth);
            for(float z=parking-11;z<=parking+11;z+=4.4f)
                Box(4,side*(hangarHalf+.04f),5.8f,z,.10f,10.6f,.24f);
            Box(4,side*(hangarHalf-.37f),5.8f,half+.36f,.74f,10.6f,.74f);
            Box(3,side*(hangarHalf-.80f),9.5f,half+.19f,.25f,.45f,.30f);
            Box(1,side*9.6f,.51f,parking,.15f,.02f,24.5f);
        }
        Box(2,0,5.8f,parking+hangarDepth*.5f-.35f,hangarHalf*2,10.6f,.7f);
        Box(4,0,roof,parking,hangarHalf*2,.70f,hangarDepth);
        Box(4,0,10.8f,half+.32f,hangarHalf*2,.9f,.64f);
        for(float x=-8f;x<=8f;x+=4f)
            Box(2,x,roof+.39f,parking,.14f,.09f,hangarDepth);
        root.GetComponent<MeshFilter>().sharedMesh=mesh.Build("Lunar Airport · runway and single shuttle hangar");
        root.GetComponent<MeshRenderer>().sharedMaterials=new[]{
            material("Airport basalt deck",new Color(.115f,.135f,.16f)),
            material("Airport white markings",new Color(.82f,.86f,.86f)),
            material("Airport graphite frame",new Color(.28f,.33f,.38f)),
            Glow(material,"Airport guidance lights",new Color(.30f,.95f,.77f)),
            material("Airport aluminum cladding",new Color(.56f,.61f,.64f))};
        var collider=root.GetComponent<BoxCollider>();
        collider.center=new Vector3(0,.25f,0);
        collider.size=new Vector3(edge*2,.50f,half*2);
        var hangarFloor=new GameObject("Hangar deck",typeof(BoxCollider));
        hangarFloor.transform.SetParent(root.transform,false);
        var floor=hangarFloor.GetComponent<BoxCollider>();
        floor.center=new Vector3(0,.25f,parking);
        floor.size=new Vector3(hangarHalf*2,.50f,hangarDepth);
        root.SetActive(false);
        return root;
    }

    internal static (Transform root,Transform exhaust,Transform gear) Shuttle(Transform parent,Func<string,Color,Material> material)
    {
        var root=new GameObject("Space Shuttle").transform;
        root.SetParent(parent,false);
        var skin=material("Shuttle ceramic body",new Color(.90f,.91f,.89f));
        var dark=material("Shuttle heat shielding",new Color(.09f,.12f,.16f));
        var mint=material("Shuttle engine alloy",new Color(.32f,.36f,.40f));
        var glass=material("Shuttle cockpit glazing",new Color(.07f,.23f,.38f));
        var white=material("Shuttle insignia white",new Color(.92f,.92f,.89f));
        var red=material("Shuttle insignia red",new Color(.75f,.15f,.21f));
        var blue=material("Shuttle insignia blue",new Color(.12f,.21f,.42f));
        var mesh=new ExpeditionMesh(7);
        // Each section is an asymmetric ellipse. The lower sectors share the black heat shield.
        (float z,float halfWidth,float center,float top,float bottom)[] sections={
            (-7.33f,1.95f,2.88f,1.40f,1.12f),(-6.65f,2.47f,3.05f,1.55f,1.56f),
            (-3.9f,2.51f,3.02f,1.90f,1.82f),(3.25f,2.40f,2.98f,1.92f,1.73f),
            (4.8f,2.25f,2.93f,2.01f,1.66f),(5.65f,2.09f,2.84f,1.84f,1.54f),
            (6.48f,1.91f,2.66f,1.48f,1.39f),(7.16f,1.71f,2.48f,1.20f,1.21f),
            (7.74f,1.37f,2.37f,1.02f,1.02f),(8.24f,.92f,2.36f,.74f,.74f),
            (8.55f,.49f,2.39f,.45f,.45f),(8.68f,.05f,2.4f,.05f,.05f)};
        const int sides=40;
        for(int ring=0;ring<sections.Length-1;ring++)
        for(int i=0;i<sides;i++)
        {
            float a=i*Mathf.PI*2/sides,b=(i+1)*Mathf.PI*2/sides;
            bool glazing=(ring is 5 or 6) && (i is >=3 and <=7 or >=9 and <=10 or >=12 and <=16);
            int surface=glazing?3:i>=21 || ring>=9?1:0;
            mesh.SmoothQuad(surface,Profile(ring,a),Profile(ring,b),Profile(ring+1,b),Profile(ring+1,a),
                Normal(ring,a),Normal(ring,b),Normal(ring+1,b),Normal(ring+1,a));
        }
        Vector3 Profile(int ring,float angle)
        {
            var section=sections[ring];
            float dy=Mathf.Sin(angle);
            return new Vector3(section.halfWidth*Mathf.Cos(angle),
                section.center+dy*(dy>=0f?section.top:section.bottom),section.z);
        }
        Vector3 Normal(int ring,float angle)
        {
            Vector3 tangent=Profile(ring,angle+.01f)-Profile(ring,angle-.01f);
            Vector3 length=Profile(Mathf.Min(sections.Length-1,ring+1),angle)-Profile(Mathf.Max(0,ring-1),angle);
            return Vector3.Cross(tangent,length).normalized;
        }
        foreach(int side in new[]{-1,1})
        {
            Vector3 a=new(side*1.75f,2.04f,3.18f),b=new(side*8.35f,2.09f,-5.18f),
                c=new(side*8.13f,2.08f,-6.73f),d=new(side*1.75f,2.19f,-6.86f);
            if(side<0) (a,d,b,c)=(d,a,c,b);
            Vector3 inset=Vector3.down*.38f;
            mesh.Quad(0,a,b,c,d);
            mesh.Quad(1,d+inset,c+inset,b+inset,a+inset);
            mesh.Quad(1,b,a,a+inset,b+inset);
            mesh.Quad(1,c,b,b+inset,c+inset);
            mesh.Quad(1,d,c,c+inset,d+inset);
            mesh.Box(2,new Vector3(side*2.52f,3.08f,-1.7f),new Vector3(.12f,.26f,8.1f),Quaternion.identity);
            mesh.Tube(1,new Vector3(side*2.55f,3.10f,-6.1f),new Vector3(side*2.7f,3.1f,-7.13f),.28f,.45f);
            for(int i=0;i<7;i++)
                mesh.Box(i%2==0?5:4,new Vector3(side*2.49f,3.50f+i*.095f,-3.85f),
                    new Vector3(.08f,.095f,1.24f),Quaternion.identity);
            mesh.Box(6,new Vector3(side*2.55f,3.93f,-3.48f),new Vector3(.095f,.37f,.52f),Quaternion.identity);
        }
        mesh.Box(1,new Vector3(2.42f,2.95f,-.2f),new Vector3(.16f,1.9f,3.8f),Quaternion.identity);
        mesh.Box(0,new Vector3(2.51f,2.95f,-.2f),new Vector3(.10f,1.64f,3.56f),Quaternion.identity);
        mesh.Box(2,new Vector3(2.58f,2.95f,1.34f),new Vector3(.04f,.24f,.21f),Quaternion.identity);
        var finLeading=new Vector3(0,4.65f,-2.4f);
        var finTip=new Vector3(0,8.9f,-6.05f);
        var finTipTrailing=new Vector3(0,8.70f,-6.78f);
        var finTrailing=new Vector3(0,4.6f,-7.12f);
        Vector3 finThickness=Vector3.right*.16f;
        mesh.Quad(0,finTrailing+finThickness,finTipTrailing+finThickness,finTip+finThickness,finLeading+finThickness);
        mesh.Quad(0,finLeading-finThickness,finTip-finThickness,finTipTrailing-finThickness,finTrailing-finThickness);
        mesh.Quad(1,finLeading-finThickness,finTip-finThickness,finTip+finThickness,finLeading+finThickness);
        mesh.Quad(1,finTip-finThickness,finTipTrailing-finThickness,finTipTrailing+finThickness,finTip+finThickness);
        mesh.Quad(1,finTipTrailing-finThickness,finTrailing-finThickness,finTrailing+finThickness,finTipTrailing+finThickness);
        foreach(float x in new[]{-1.19f,1.19f})
        {
            mesh.Tube(0,new Vector3(x,3,-4.6f),new Vector3(x,3,-7.43f),.48f,1.01f,24);
            mesh.Tube(1,new Vector3(x,3,-7.20f),new Vector3(x,3,-8.18f),.51f,.84f,24);
            mesh.Tube(2,new Vector3(x,3,-8.18f),new Vector3(x,3,-8.27f),.85f,.80f,24);
            mesh.Tube(1,new Vector3(x,3,-8.27f),new Vector3(x,3,-7.51f),.80f,.46f,24);
        }
        Part(root,"Shuttle airframe",mesh,new[]{skin,dark,mint,glass,white,red,blue});
        var gearMesh=new ExpeditionMesh(2);
        foreach(var wheel in new[]{new Vector3(0,.43f,5.25f),new Vector3(-2.2f,.43f,MainGearZ),new Vector3(2.2f,.43f,MainGearZ)})
        {
            gearMesh.Tube(0,wheel+Vector3.up*.25f,wheel+Vector3.up*1.38f,.14f,.20f,8);
            gearMesh.Tube(1,wheel-Vector3.right*.34f,wheel+Vector3.right*.34f,.43f,.43f,14);
        }
        var gear=Part(root,"Retractable landing gear",gearMesh,new[]{skin,dark});
        var plume=new ExpeditionMesh(1);
        foreach(float x in new[]{-1.19f,1.19f})
            plume.Tube(0,new Vector3(x,3,-8.24f),new Vector3(x,3,-14.5f),.56f,.03f,12);
        var exhaust=Part(root,"Shuttle engine plumes",plume,new[]{Glow(material,"Shuttle thrust",new Color(.36f,.61f,1f))});
        exhaust.gameObject.SetActive(false);
        return (root,exhaust,gear);
    }

    static Transform Part(Transform parent,string name,ExpeditionMesh mesh,Material[] materials)
    {
        var part=new GameObject(name,typeof(MeshFilter),typeof(MeshRenderer));
        part.transform.SetParent(parent,false);
        part.GetComponent<MeshFilter>().sharedMesh=mesh.Build(name);
        part.GetComponent<MeshRenderer>().sharedMaterials=materials;
        part.AddComponent<ExpeditionMeshLifetime>();
        return part.transform;
    }

    static Material Glow(Func<string,Color,Material> factory,string name,Color color)
    {
        var material=factory(name,color);
        material.EnableKeyword("_EMISSION");
        material.SetColor("_EmissionColor",color*1.35f);
        return material;
    }
}
