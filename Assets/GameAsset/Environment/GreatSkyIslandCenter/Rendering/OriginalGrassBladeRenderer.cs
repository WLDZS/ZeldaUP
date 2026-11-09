using System;
using UnityEngine;
using UnityEngine.Rendering;

// Shared original leaf pools are instanced per nearby source patch. No leaf
// GameObjects or per-frame mesh generation are created.
[ExecuteAlways]
public sealed class OriginalGrassBladeRenderer : MonoBehaviour
{
    [Serializable]
    public sealed class Tile
    {
        public Vector2 sourceMin;
        public float size;
        public Vector2 unityYRange;
        public Material[] materials;
        public byte[] activeMask;
    }

    public Mesh[] sourcePools;
    public Tile[] tiles;
    public float patchSize;
    public float drawDistance=30;
    public Vector2 gridOrigin=new Vector2(-600,300);
    readonly Matrix4x4[] matrices=new Matrix4x4[1023];

    void OnEnable()=>RenderPipelineManager.beginCameraRendering+=Render;
    void OnDisable()=>RenderPipelineManager.beginCameraRendering-=Render;

    void Render(ScriptableRenderContext context,Camera camera)
    {
        if(!isActiveAndEnabled || patchSize<=0 || tiles==null || sourcePools==null || (sourcePools.Length!=4 && sourcePools.Length!=8))
            return;
        if(camera.cameraType!=CameraType.Game && camera.cameraType!=CameraType.SceneView)return;
        if(camera.cameraType==CameraType.Game && camera.gameObject.scene!=gameObject.scene)return;
        if((camera.cullingMask&(1<<gameObject.layer))==0)return;
        Vector3 cp=camera.transform.position;
        Vector2 sourceCamera=new Vector2(375-cp.x,cp.z+1325);
        float radius=drawDistance+patchSize*3;
        foreach(Tile tile in tiles)
        {
            float cx=Mathf.Clamp(sourceCamera.x,tile.sourceMin.x,tile.sourceMin.x+tile.size);
            float cz=Mathf.Clamp(sourceCamera.y,tile.sourceMin.y,tile.sourceMin.y+tile.size);
            if((sourceCamera-new Vector2(cx,cz)).sqrMagnitude>radius*radius)continue;
            var worldBounds=new Bounds(new Vector3(375-tile.sourceMin.x-tile.size*.5f,
                (tile.unityYRange.x+tile.unityYRange.y)*.5f,tile.sourceMin.y+tile.size*.5f-1325),
                new Vector3(tile.size+patchSize,tile.unityYRange.y-tile.unityYRange.x+4,tile.size+patchSize));
            for(int variant=0;variant<sourcePools.Length/4;variant++)
            for(int quadrant=0;quadrant<4;quadrant++)
            {
                float span=patchSize;
                int minX=Mathf.FloorToInt((Mathf.Max(tile.sourceMin.x,sourceCamera.x-radius)-gridOrigin.x)/span);
                int maxX=Mathf.FloorToInt((Mathf.Min(tile.sourceMin.x+tile.size,sourceCamera.x+radius)-gridOrigin.x)/span);
                int minZ=Mathf.FloorToInt((Mathf.Max(tile.sourceMin.y,sourceCamera.y-radius)-gridOrigin.y)/span);
                int maxZ=Mathf.FloorToInt((Mathf.Min(tile.sourceMin.y+tile.size,sourceCamera.y+radius)-gridOrigin.y)/span);
                int count=0;
                var rp=new RenderParams(tile.materials[variant])
                {
                    camera=camera,layer=gameObject.layer,worldBounds=worldBounds,
                    shadowCastingMode=ShadowCastingMode.Off,receiveShadows=true,
                    lightProbeUsage=LightProbeUsage.Off
                };
                for(int z=minZ;z<=maxZ;z++)
                for(int x=minX;x<=maxX;x++)
                {
                    // Native owns four shared distributions. This source-grid
                    // parity selector keeps them distinct without duplicating
                    // all four leaf pools on each patch.
                    if(((x&1)|((z&1)<<1))!=quadrant)continue;
                    float sx=gridOrigin.x+x*span,sz=gridOrigin.y+z*span;
                    if((sourceCamera-new Vector2(sx+span*.5f,sz+span*.5f)).sqrMagnitude>radius*radius)continue;
                    int maskX=Mathf.FloorToInt((sx-tile.sourceMin.x)/tile.size*64);
                    int maskZ=Mathf.FloorToInt((sz-tile.sourceMin.y)/tile.size*64);
                    if(maskX<0 || maskX>=64 || maskZ<0 || maskZ>=64 || tile.activeMask[maskZ*64+maskX]==0)continue;
                    matrices[count++]=Matrix4x4.TRS(new Vector3(375-sx,0,sz-1325),Quaternion.identity,new Vector3(-span,1,span));
                    if(count==matrices.Length)
                    {
                        Graphics.RenderMeshInstanced(rp,sourcePools[variant*4+quadrant],0,matrices,count);
                        count=0;
                    }
                }
                if(count>0)Graphics.RenderMeshInstanced(rp,sourcePools[variant*4+quadrant],0,matrices,count);
            }
        }
    }
}
