using System;
using UnityEngine;

internal static class ShuttleModels
{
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
        var skin=material("Shuttle brushed titanium",new Color(.72f,.77f,.81f));
        var dark=material("Shuttle heat shielding",new Color(.09f,.12f,.16f));
        var mint=material("Shuttle mint trim",new Color(.31f,.70f,.63f));
        var glass=material("Shuttle cockpit glazing",new Color(.07f,.23f,.38f));
        var white=material("Shuttle insignia white",new Color(.92f,.92f,.89f));
        var red=material("Shuttle insignia red",new Color(.75f,.15f,.21f));
        var blue=material("Shuttle insignia blue",new Color(.12f,.21f,.42f));
        var mesh=new ExpeditionMesh(7);
        mesh.Tube(0,new Vector3(0,3,-7.2f),new Vector3(0,3,3.9f),2.52f,2.38f,28);
        mesh.Tube(0,new Vector3(0,3,3.9f),new Vector3(0,2.9f,7.2f),2.38f,1.26f,28);
        mesh.Tube(0,new Vector3(0,2.9f,7.2f),new Vector3(0,2.65f,9f),1.26f,.08f,28);
        mesh.Box(1,new Vector3(0,1.14f,.22f),new Vector3(3.9f,.59f,13.8f),Quaternion.identity);
        mesh.Box(1,new Vector3(0,5.34f,-1.7f),new Vector3(.075f,.035f,7.9f),Quaternion.identity);
        foreach(int side in new[]{-1,1})
        {
            Vector3 a=new(side*1.7f,2.38f,3.1f),b=new(side*8.4f,2.21f,-4.8f),c=new(side*8.2f,2.19f,-6.8f),d=new(side*1.8f,2.31f,-6.7f);
            if(side>0) mesh.Quad(0,d,c,b,a); else mesh.Quad(0,a,b,c,d);
            a-=Vector3.up*.39f; b-=Vector3.up*.39f; c-=Vector3.up*.39f; d-=Vector3.up*.39f;
            if(side>0) mesh.Quad(1,a,b,c,d); else mesh.Quad(1,d,c,b,a);
            mesh.Tube(2,new Vector3(side*6.9f,2.31f,-5.7f),new Vector3(side*8.35f,2.24f,-5.6f),.18f,.17f,8);
            mesh.Box(3,new Vector3(side*1.10f,4.50f,5.82f),new Vector3(1.23f,.19f,1.25f),Quaternion.Euler(23f,side*18f,side*-18f));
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
        mesh.Face(0,new Vector3(0,5,-2.2f),new Vector3(0,8.8f,-6.2f),new Vector3(0,5,-7.1f));
        mesh.Face(0,new Vector3(0,5,-7.1f),new Vector3(0,8.8f,-6.2f),new Vector3(0,5,-2.2f));
        foreach(float x in new[]{-1.48f,0f,1.48f})
        {
            mesh.Tube(1,new Vector3(x,3,-6.73f),new Vector3(x,3,-8.22f),.42f,.74f,16);
            mesh.Tube(2,new Vector3(x,3,-8.21f),new Vector3(x,3,-8.43f),.74f,.60f,16);
        }
        Part(root,"Shuttle airframe",mesh,new[]{skin,dark,mint,glass,white,red,blue});
        var gearMesh=new ExpeditionMesh(2);
        foreach(var wheel in new[]{new Vector3(0,.43f,5.25f),new Vector3(-2.2f,.43f,-3.9f),new Vector3(2.2f,.43f,-3.9f)})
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
