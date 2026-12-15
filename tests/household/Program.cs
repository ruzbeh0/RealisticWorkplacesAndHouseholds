using Colossal.Mathematics;
using Game.Economy;
using Game.Prefabs;
using Game.Simulation;
using RealisticWorkplacesAndHouseholds;
using RealisticWorkplacesAndHouseholds.Components;
using RealisticWorkplacesAndHouseholds.Jobs;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;

internal static class Program
{
    private static int passed;
    private static void Main()
    {
        Run("medium-density capacity one recomputes from valid geometry", MediumCapacityOne);
        Run("zero geometry cannot permanently lock later valid apartments to one", GeometryRecovery);
        Run("low-rent and mixed buildings are not treated as detached single-family homes", OtherApartments);
        Run("detached single-family capacity one remains protected", DetachedSingleFamily);
        Run("captured waterfront single-family geometry keeps capacity one", WaterfrontSingleFamily);
        Run("unknown and old-town ambience preserve capacity-one homes", UnknownAmbienceSingleFamily);
        Run("wide rowhomes converted to apartments recover from capacity one", WideRowhomeCapacityOne);
        Run("rowhome footprint factor is applied only once", RowhomeSingleFootprint);
        Run("conservative footprint reduction is bounded and can be disabled", FootprintLimit);
        Run("ray/mesh policy stays neutral for already-full footprints", NeutralFootprint);
        Run("nonfinite footprint metadata and invalid limits stay bounded", FootprintEdgeCases);
        Run("positive and negative identity quaternions preserve geometry", IdentityQuaternionSigns);
        Run("rotation that fits the lot bypasses raw-axis clipping", RotatedLotFit);
        Run("identity and nonfitting transforms retain lot clipping", ConservativeLotClip);
        Run("production job uses rotation-fit policy without shared helper changes", JobRotationFit);
        Run("captured mixed signature and Unite geometry retain fitting raw floor area", CapturedSignatureGeometry);
        Run("captured Unite rotation and position fit the lot without losing raw floor area", ActualUniteTransform);
        Run("diagonal nonfitting rotation preserves old clipping behavior", DiagonalFallback);
        Run("fit tolerance accepts one-centimeter noise and rejects larger overflow", FitTolerance);
        Run("ABC household ownership remains respected", ABCOverride);
        Run("repeated calculations retain stable capacity and rent multiplier", StableCapacity);
        Console.WriteLine($"PASS: {passed} household geometry regression cases.");
    }
    private static void Run(string name,Action test)
    { test();passed++;Console.WriteLine("PASS "+name); }
    private static void Check(bool condition,string message)
    {if(!condition)throw new InvalidOperationException(message);}
    private static void Equal(int expected,int actual,string message)
    {Check(expected==actual,$"{message}: expected {expected}, got {actual}");}
    private static bool Near(float a,float b)=>Math.Abs(a-b)<0.001f;

    private sealed class Fixture
    {
        public readonly EntityManager Manager=new();
        public readonly Entity Zone,Mesh,Prefab;
        public bool SingleFamily=true,RowhomeFormula=false,RowhomeBasement=false;
        public int MaximumFootprintReduction=5;
        public float ApartmentArea=90;
        public Fixture(int initial=2,float width=24,float length=24,float height=18,GroupAmbienceType ambience=GroupAmbienceType.ResidentialMedium,
            ZoneFlags flags=0,float footprint=1,Resource sold=Resource.NoResource,int2? lot=null,quaternion? rotation=null)
        {
            SystemAPI.Manager=Manager;
            Zone=Manager.Create();Mesh=Manager.Create();Prefab=Manager.Create();
            Manager.AddComponentData(Zone,new ZoneData {m_AreaType=Game.Zones.AreaType.Residential,m_ZoneFlags=flags});
            Manager.AddComponentData(Mesh,new MeshData {m_State=MeshFlags.Base,m_DecalLayer=Game.Rendering.DecalLayers.Buildings,
                m_Bounds=new Bounds3(new float3(-width/2,0,-length/2),new float3(width/2,height,length/2))});
            Manager.AddBuffer<SubMesh>(Prefab).Add(new SubMesh {m_SubMesh=Mesh,m_Position=new float3(0),m_Rotation=rotation??quaternion.identity});
            Manager.AddComponentData(Prefab,new BuildingData {m_LotSize=lot??new int2(4,4)});
            Manager.AddComponentData(Prefab,new BuildingPropertyData {m_ResidentialProperties=initial,m_SpaceMultiplier=1,m_AllowedSold=sold});
            Manager.AddComponentData(Prefab,new SpawnableBuildingData {m_ZonePrefab=Zone,m_Level=1});
            Manager.AddComponentData(Prefab,new GroupAmbienceData {m_AmbienceType=ambience});
            Manager.AddComponentData(Prefab,new UsableFootprintFactor {Value=footprint});
        }
        public int Capacity=>Manager.GetComponentData<BuildingPropertyData>(Prefab).m_ResidentialProperties;
        public float SpaceMultiplier=>Manager.GetComponentData<BuildingPropertyData>(Prefab).m_SpaceMultiplier;
        public void Calculate()
        {
            var job=new UpdateHouseholdJob
            {
                EntityTypeHandle=new(),BuildingDataHandle=new(),BuildingPropertyDataHandle=new(),SubMeshHandle=new(),SpawnableBuildingHandle=new(),GroupAmbienceDataHandle=new(),
                meshDataLookup=new(Manager),ZoneDataLookup=new(Manager),PrefabDataLookup=new(Manager),AssetPackDataLookup=new(Manager),
                AssetPackElementBufferLookup=new(Manager),ABCHouseholdOverrideLookup=new(Manager),UffLookup=new(Manager),RowHomeLikeLookup=new(Manager),
                PrefabNameMap=new NativeParallelHashMap<Entity,FixedString64Bytes>(4,Allocator.Temp),
                AssetPackFactorsLookup=new NativeParallelHashMap<Entity,float3>(4,Allocator.Temp),
                sqm_per_apartment=ApartmentArea,sqm_per_apartment_lowrent=70,residential_avg_floor_height=3,
                enable_low_density_roof_deduction=false,low_density_roof_deduction=1.5f,
                rowhome_apt_per_floor=1,rowhome_basement=RowhomeBasement,units_per_elevator=70,single_family=SingleFamily,
                allow_shared_single_family_homes=false,shared_single_family_home_rate=10,luxury_highrise_less_apt=true,
                lv4_increase=.1f,lv5_increase=.2f,hallway_pct=.1f,global_reduction=0,sqm_per_apartment_lowdensity=150,
                enable_rh_apt_per_floor=RowhomeFormula,residential_footprint_max_reduction=MaximumFootprintReduction
            };
            job.Execute(new ArchetypeChunk(Manager,new[]{Prefab}),0,false,default);
        }
    }
    private static void MediumCapacityOne()
    {var f=new Fixture(initial:1);f.Calculate();Equal(34,f.Capacity,"Medium apartment capacity");}
    private static void GeometryRecovery()
    {
        var f=new Fixture();var mesh=f.Manager.GetComponentData<MeshData>(f.Mesh);var missing=mesh;missing.m_State=0;
        f.Manager.SetComponentData(f.Mesh,missing);f.Calculate();
        f.Manager.SetComponentData(f.Mesh,mesh);f.Calculate();Equal(34,f.Capacity,"Valid geometry recovers after an empty calculation");
    }
    private static void OtherApartments()
    {
        var lowRent=new Fixture(initial:1,ambience:GroupAmbienceType.ResidentialLowRent);lowRent.Calculate();Check(lowRent.Capacity>1,"Low-rent apartments remained at one");
        var mixed=new Fixture(initial:1,ambience:GroupAmbienceType.ResidentialMixed,sold:Resource.Food);mixed.Calculate();Equal(29,mixed.Capacity,"Mixed apartments subtract ground-floor shop");
    }
    private static void DetachedSingleFamily()
    {
        var f=new Fixture(initial:1,width:8,length:8,height:6,ambience:GroupAmbienceType.ResidentialLow);f.Calculate();Equal(1,f.Capacity,"Detached single-family home");
        Check(!ResidentialGeometry.ShouldRecalculate(true,1,true,false),"Detached single-family guard changed");
        Check(ResidentialGeometry.ShouldRecalculate(true,1,false,false),"Apartment guard did not open");
        Check(ResidentialGeometry.ShouldRecalculate(true,1,true,true),"Commercial mixed building was blocked");
    }
    private static void RowhomeSingleFootprint()
    {
        var f=new Fixture(width:16,length:32,height:12,ambience:GroupAmbienceType.ResidentialLow,flags:ZoneFlags.SupportNarrow,footprint:.95f);
        f.Calculate();Equal(19,f.Capacity,"Single application of 0.95 footprint factor");
        var neutral=new Fixture(width:16,length:32,height:12,ambience:GroupAmbienceType.ResidentialLow,flags:ZoneFlags.SupportNarrow);
        neutral.Calculate();Equal(20,neutral.Capacity,"Neutral rowhome control");
    }
    private static void WaterfrontSingleFamily()
    {
        // NA_ResidentialLowWaterfront01_L3_4x4: captured native mesh bounds,
        // lot, level and UFF. Its valid geometry must not imply apartment zoning.
        var f=new Fixture(initial:1,width:29.1f,length:28.40039f,height:5.76025f,
            ambience:GroupAmbienceType.WaterfrontLow,footprint:.4579999f);
        var mesh=f.Manager.GetComponentData<MeshData>(f.Mesh);
        mesh.m_Bounds=new Bounds3(new float3(-14.20536f,0,-14.2002f),new float3(14.89465f,5.76025f,14.2002f));
        f.Manager.SetComponentData(f.Mesh,mesh);
        var spawn=f.Manager.GetComponentData<SpawnableBuildingData>(f.Prefab);spawn.m_Level=3;f.Manager.SetComponentData(f.Prefab,spawn);
        f.Calculate();Equal(1,f.Capacity,"Captured waterfront single-family capacity");
        Check(Near(1,f.SpaceMultiplier),"Protected waterfront home changed its rent multiplier");
        f.SingleFamily=false;f.Calculate();Check(f.Capacity>1,"Waterfront control geometry did not exercise the guard");
    }
    private static void UnknownAmbienceSingleFamily()
    {
        foreach(var ambience in new[]{GroupAmbienceType.None,GroupAmbienceType.OldTown,(GroupAmbienceType)255})
        {
            var f=new Fixture(initial:1,width:24,length:24,height:18,ambience:ambience);
            f.Calculate();Equal(1,f.Capacity,$"Protected capacity for {ambience}");
            f.SingleFamily=false;f.Calculate();Equal(34,f.Capacity,$"Geometry control for {ambience}");
        }
    }
    private static void WideRowhomeCapacityOne()
    {
        var f=new Fixture(initial:1,width:24,length:24,height:18,
            ambience:GroupAmbienceType.ResidentialLow,flags:ZoneFlags.SupportNarrow);
        f.Calculate();Equal(34,f.Capacity,"Wide rowhome converted to an apartment block");
    }
    private static void FootprintLimit()
    {
        Check(Near(.95f,ResidentialGeometry.LimitFootprint(.35f,5)),"Default floor must be0.95");
        Check(Near(1,ResidentialGeometry.LimitFootprint(.35f,0)),"Zero maximum reduction must disable footprint reduction");
        Check(Near(.75f,ResidentialGeometry.LimitFootprint(.35f,25)),"Optional stronger reduction must retain0.75floor");
        Check(Near(.75f,ResidentialGeometry.LimitFootprint(.35f,100)),"Maximum reduction option must be bounded");
        var conservative=new Fixture(width:100,length:100,height:30,lot:new int2(13,13),footprint:.35f);conservative.Calculate();
        var neutral=new Fixture(width:100,length:100,height:30,lot:new int2(13,13),footprint:1);neutral.Calculate();
        Check(conservative.Capacity >= (int)Math.Floor(neutral.Capacity*.95)-1,"Conservative example lost more than footprint floor plus rounding");
        conservative.MaximumFootprintReduction=0;conservative.Calculate();Equal(neutral.Capacity,conservative.Capacity,"Disabling footprint reduction restores neutral calculation");
    }
    private static void NeutralFootprint()
    {Check(Near(1,ResidentialGeometry.LimitFootprint(1,5)),"Full footprint reduced");Check(Near(.99f,ResidentialGeometry.LimitFootprint(.99f,5)),"Small real deficit inflated");}
    private static void FootprintEdgeCases()
    {
        foreach(float value in new[]{float.NaN,float.PositiveInfinity,float.NegativeInfinity})
            Check(Near(1,ResidentialGeometry.LimitFootprint(value,5)),"Nonfinite footprint metadata must be neutral");
        Check(Near(.95f,ResidentialGeometry.LimitFootprint(-1,5)),"Negative raw factor escaped the conservative floor");
        Check(Near(1,ResidentialGeometry.LimitFootprint(2,5)),"Raw factor above one inflated capacity");
        Check(Near(1,ResidentialGeometry.LimitFootprint(.2f,-100)),"Negative maximum reduction must disable reduction");
        Check(Near(.75f,ResidentialGeometry.LimitFootprint(.2f,100)),"Maximum reduction above25 escaped the lower bound");
    }
    private static void IdentityQuaternionSigns()
    {
        var positive=new Fixture(rotation:quaternion.identity);
        var negative=new Fixture(rotation:new quaternion(0,0,0,-1));
        var a=ResidentialGeometry.GetTransformedBounds(positive.Manager.GetBuffer<SubMesh>(positive.Prefab),new ComponentLookup<MeshData>(positive.Manager),out bool aChanged);
        var b=ResidentialGeometry.GetTransformedBounds(negative.Manager.GetBuffer<SubMesh>(negative.Prefab),new ComponentLookup<MeshData>(negative.Manager),out bool bChanged);
        Check(!aChanged&&!bChanged,"Equivalent identity quaternion signs must not enable a transform bypass");
        Check(math.all(a.min==b.min)&&math.all(a.max==b.max),"Equivalent identity quaternions produced different geometry");
        positive.Calculate();negative.Calculate();Equal(positive.Capacity,negative.Capacity,"Equivalent identity capacity");
    }
    private static void RotatedLotFit()
    {
        var raw=new Bounds3(new float3(-23.5f,0,-47.5f),new float3(23.5f,30,47.5f));
        var rotated=new Bounds3(new float3(-47.5f,0,-23.5f),new float3(47.5f,30,23.5f));
        var size=ResidentialGeometry.ClipToLot(raw,rotated,new int2(14,8),true);
        Check(Near(size.x,47)&&Near(size.z,95),"A fitting rotation lost raw floor area");
    }
    private static void ConservativeLotClip()
    {
        var raw=new Bounds3(new float3(-23.5f,0,-47.5f),new float3(23.5f,30,47.5f));
        var identity=ResidentialGeometry.ClipToLot(raw,raw,new int2(14,8),false);
        Check(Near(identity.x,47)&&Near(identity.z,64),"Identity asset bypassed lot clipping");
        var oversized=new Bounds3(new float3(-100,0,-100),new float3(100,30,100));
        var clipped=ResidentialGeometry.ClipToLot(raw,oversized,new int2(14,8),true);
        Check(Near(clipped.x,47)&&Near(clipped.z,64),"Nonfitting transform bypassed lot clipping");
    }
    private static void JobRotationFit()
    {
        var rotation=quaternion.AxisAngle(new float3(0,1,0),math.PI/2);
        var f=new Fixture(width:47,length:95,height:30,lot:new int2(14,8),rotation:rotation);
        f.Calculate();Equal(446,f.Capacity,"Actual job rotated floor area");
        var transformed=ResidentialGeometry.GetTransformedBounds(f.Manager.GetBuffer<SubMesh>(f.Prefab),new ComponentLookup<MeshData>(f.Manager),out bool hasTransform);
        Check(hasTransform&&Near(transformed.max.x-transformed.min.x,95)&&Near(transformed.max.z-transformed.min.z,47),"SubMesh rotation not applied by residential helper");
    }
    private static void CapturedSignatureGeometry()
    {
        // Bounds and lots captured from the installed assets on December6. Rotation
        // here is an explicit90-degree regression fixture, not inferred metadata.
        var rotation=quaternion.AxisAngle(new float3(0,1,0),math.PI/2);
        foreach(var item in new[]
        {
            (name:"Pack10-MSignature03",min:new float3(-23.80677f,0,-47.6124f),max:new float3(23.80677f,134.8344f,47.61241f),lot:new int2(14,8),ambience:GroupAmbienceType.ResidentialMixed,sold:Resource.Food),
            (name:"Unite d'Habitation",min:new float3(-9.432531f,0,-51.38943f),max:new float3(22.35569f,55.46954f,48.93176f),lot:new int2(15,8),ambience:GroupAmbienceType.ResidentialHigh,sold:Resource.NoResource)
        })
        {
            var rotated=new Fixture(width:item.max.x-item.min.x,length:item.max.z-item.min.z,height:item.max.y,ambience:item.ambience,sold:item.sold,lot:item.lot,rotation:rotation);
            var raw=new Bounds3(item.min,item.max);
            var mesh=rotated.Manager.GetComponentData<MeshData>(rotated.Mesh);mesh.m_Bounds=raw;rotated.Manager.SetComponentData(rotated.Mesh,mesh);
            rotated.Calculate();
            var transformed=ResidentialGeometry.GetTransformedBounds(rotated.Manager.GetBuffer<SubMesh>(rotated.Prefab),new ComponentLookup<MeshData>(rotated.Manager),out bool transformedFlag);
            var size=ResidentialGeometry.ClipToLot(raw,transformed,item.lot,transformedFlag);
            Check(Near(size.x,item.max.x-item.min.x)&&Near(size.z,item.max.z-item.min.z),item.name+" lost raw floor area despite fitting rotation");
            // Compare the actual job with an identity version of exactly the same mesh.
            var identity=new Fixture(width:item.max.x-item.min.x,length:item.max.z-item.min.z,height:item.max.y,ambience:item.ambience,sold:item.sold,lot:item.lot);
            var identityMesh=identity.Manager.GetComponentData<MeshData>(identity.Mesh);identityMesh.m_Bounds=raw;identity.Manager.SetComponentData(identity.Mesh,identityMesh);
            identity.Calculate();
            Check(rotated.Capacity>identity.Capacity,item.name+" fixture failed to demonstrate corrected rotation/lot interaction");
        }
    }
    private static void DiagonalFallback()
    {
        var rotation=quaternion.AxisAngle(new float3(0,1,0),math.PI/4);
        var f=new Fixture(width:47,length:95,height:30,lot:new int2(14,8),rotation:rotation);
        f.Calculate();Equal(297,f.Capacity,"Diagonal transformed AABB must not inflate floor area");
    }
    private static void ActualUniteTransform()
    {
        // Actual SubMesh bounds/rotation/position captured from the installed asset.
        var raw=new Bounds3(new float3(-9.432531f,0,-51.38943f),new float3(22.35569f,55.46954f,48.93176f));
        var f=new Fixture(width:31.78822f,length:100.3212f,height:55.46954f,ambience:GroupAmbienceType.ResidentialHigh,
            lot:new int2(15,8),rotation:new quaternion(0,.5744696f,0,-.8185259f));
        var mesh=f.Manager.GetComponentData<MeshData>(f.Mesh);mesh.m_Bounds=raw;f.Manager.SetComponentData(f.Mesh,mesh);
        var submeshes=f.Manager.GetBuffer<SubMesh>(f.Prefab);var submesh=submeshes[0];
        submesh.m_Position=new float3(-1.17175f,0,-1.945313f);submeshes[0]=submesh;
        var spawn=f.Manager.GetComponentData<SpawnableBuildingData>(f.Prefab);spawn.m_Level=5;f.Manager.SetComponentData(f.Prefab,spawn);
        var transformed=ResidentialGeometry.GetTransformedBounds(submeshes,new ComponentLookup<MeshData>(f.Manager),out bool hasTransform);
        var transformedSize=BuildingUtils.GetBuildingSize(transformed);
        Check(hasTransform&&transformedSize.x<=120.01f&&transformedSize.z<=64.01f,"Captured Unite transform must fit its120×64m lot");
        var size=ResidentialGeometry.ClipToLot(raw,transformed,new int2(15,8),hasTransform);
        Check(Near(size.x,31.78822f)&&Near(size.z,100.3212f),"Captured Unite transform lost raw mesh floor area");
        f.Calculate();Equal(475,f.Capacity,"Captured Unite level5 geometry capacity");
    }
    private static void FitTolerance()
    {
        var raw=new Bounds3(new float3(-23.5f,0,-47.5f),new float3(23.5f,30,47.5f));
        var noisyFit=new Bounds3(new float3(0),new float3(112.005f,30,64.005f));
        var fit=ResidentialGeometry.ClipToLot(raw,noisyFit,new int2(14,8),true);
        Check(Near(fit.z,95),"Sub-centimeter transformed fit noise should not crop floor area");
        var tooLarge=new Bounds3(new float3(0),new float3(112.02f,30,64));
        var clipped=ResidentialGeometry.ClipToLot(raw,tooLarge,new int2(14,8),true);
        Check(Near(clipped.z,64),"Overflow beyond tolerance should retain clipping");
    }
    private static void ABCOverride()
    {var f=new Fixture(initial:1);f.Manager.AddComponentData(f.Prefab,new ABCHouseholdOverride());f.Calculate();Equal(1,f.Capacity,"ABC-owned household capacity");}
    private static void StableCapacity()
    {
        var f=new Fixture();f.Calculate();int capacity=f.Capacity;float space=f.SpaceMultiplier;
        for(int i=0;i<5;i++){f.Calculate();Equal(capacity,f.Capacity,"Capacity drift");Check(Near(space,f.SpaceMultiplier),"Space-multiplier compounded");}
    }
}
