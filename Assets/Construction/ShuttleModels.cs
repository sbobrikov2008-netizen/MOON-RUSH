using System;
using UnityEngine;

internal static class ShuttleModels
{
    internal const float MainGearZ=-3.9f;
    internal static GameObject Airport(Transform parent,Func<string,Color,Material> material)
    {
        var root=new GameObject("Lunar Airport",typeof(MeshFilter),typeof(MeshRenderer),typeof(BoxCollider));
        root.transform.SetParent(parent,false);
        var mesh=new ExpeditionMesh(6);
        void Box(int surface,float x,float y,float z,float w,float h,float d) =>
            mesh.Box(surface,new Vector3(x,y,z),new Vector3(w,h,d),Quaternion.identity);
        Box(0,0,.24f,0,ShuttleConfiguration.RunwayWidth,.5f,ShuttleConfiguration.RunwayLength);
        Box(0,29,.17f,65,21,.36f,37);
        Box(0,33,.12f,34,8,.27f,28);
        for(int z=-78;z<=73;z+=9) Box(1,0,.502f,z,.30f,.02f,4.2f);
        foreach(int side in new[]{-1,1})
        {
            Box(1,side*21f,.502f,0,.18f,.02f,164);
            for(int z=-80;z<=80;z+=8)
            {
                Box(2,side*22.2f,.55f,z,.48f,.23f,.58f);
                Box(3,side*22.2f,.69f,z,.34f,.13f,.46f);
            }
            for(int mark=0;mark<5;mark++) Box(1,side*(3+mark*2.7f),.51f,-80,.8f,.025f,5.3f);
        }
        Box(2,34,2.1f,59,12,4,19);
        Box(1,34,4.16f,59,13,.44f,20);
        for(int bay=-1;bay<=1;bay++)
        {
            Box(4,27.94f,2.1f,59+bay*5.7f,.2f,2.7f,4.8f);
            for(int panel=0;panel<5;panel++) Box(2,27.80f,1.05f+panel*.51f,59+bay*5.7f,.12f,.09f,4.8f);
        }
        Box(2,-32,4.7f,69,5.1f,9.3f,5.4f);
        Box(1,-32,9.6f,69,8.2f,.6f,7.7f);
        Box(4,-32,11.1f,69,7.6f,2.5f,7f);
        Box(1,-32,12.65f,69,8.2f,.52f,7.7f);
        mesh.Tube(2,new Vector3(-32,13,69),new Vector3(-32,17,69),.10f,.06f,8);
        Box(3,-32,17.1f,69,.30f,.3f,.30f);
        for(int i=0;i<5;i++)
        {
            float x=26+i%2*4.8f,z=76+i/2*3.1f;
            Box(i%2==0?2:5,x,1.3f,z,4.1f,2.2f,2.7f);
            for(int rib=-1;rib<=1;rib++) Box(1,x+rib*1.35f,1.3f,z-1.37f,.09f,2.18f,.07f);
        }
        Box(5,27,1.2f,46,3.8f,1.65f,2.6f);
        Box(2,27,3.15f,44.7f,.6f,4.6f,.68f);
        Box(2,27,4.6f,42.7f,.54f,.5f,4.6f);
        root.GetComponent<MeshFilter>().sharedMesh=mesh.Build("Lunar Airport · runway, apron and terminal");
        root.GetComponent<MeshRenderer>().sharedMaterials=new[]{
            material("Airport basalt deck",new Color(.115f,.135f,.16f)),material("Airport white markings",new Color(.82f,.86f,.86f)),
            material("Airport graphite frame",new Color(.28f,.33f,.38f)),Glow(material,"Airport guidance lights",new Color(.30f,.95f,.77f)),
            material("Airport tower glazing",new Color(.085f,.28f,.38f)),material("Airport industrial marking",new Color(.8f,.46f,.16f))};
        var collider=root.GetComponent<BoxCollider>();
        collider.center=new Vector3(0,.23f,0);
        collider.size=new Vector3(46,.46f,172);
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
        foreach(float x in new[]{-1.48f,0f,1.48f})
        {
            mesh.Tube(1,new Vector3(x,3,-6.73f),new Vector3(x,3,-8.22f),.42f,.74f,16);
            mesh.Tube(2,new Vector3(x,3,-8.21f),new Vector3(x,3,-8.43f),.74f,.60f,16);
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
        foreach(float x in new[]{-1.48f,0f,1.48f})
            plume.Tube(0,new Vector3(x,3,-8.30f),new Vector3(x,3,-14.5f),.56f,.03f,12);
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
