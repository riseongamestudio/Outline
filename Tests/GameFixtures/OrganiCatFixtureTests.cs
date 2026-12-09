using System;
using System.Collections;
using System.IO;
using System.Linq;
using NUnit.Framework;
using Spine.Unity;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.TestTools;
using Old = RiseOn.Outline2D;
using Object = UnityEngine.Object;
namespace RiseOn.Outline.GameFixtures.Tests {
    public class OrganiCatFixtureTests {
        [UnityTest] public IEnumerator MixedSpineBoxArtAndLidPoseMatchReference() {
            var folder=Environment.GetEnvironmentVariable("RISEON_OUTLINE_ARTIFACTS"); Directory.CreateDirectory(folder);
            var data=Resources.Load<SkeletonDataAsset>("Cat/Cat_SkeletonData"); Assert.IsNotNull(data,"Copy the OrganiCat Cat fixture into this sandbox.");
            var cameraGo=new GameObject("OrganiCat fixture camera");var camera=cameraGo.AddComponent<Camera>();camera.transform.position=new Vector3(0,0,-10);camera.orthographic=true;camera.orthographicSize=3;camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=Color.gray;
            var output=new RenderTexture(512,512,24,RenderTextureFormat.ARGB32);output.Create();camera.targetTexture=output;
            var root=new GameObject("OrganiCat selected group");root.AddComponent<SortingGroup>().sortingOrder=300;
            var cat=SkeletonAnimation.NewSkeletonAnimationGameObject(data);cat.transform.SetParent(root.transform,false);cat.enabled=false;cat.Update(0);cat.LateUpdate();
            var art=Resources.LoadAll<Sprite>("BoxArt");Assert.IsNotEmpty(art,"Copy the Box sprite textures into this sandbox.");
            var lid=new GameObject("Box lid");lid.transform.SetParent(root.transform,false);var sprite=lid.AddComponent<SpriteRenderer>();sprite.sprite=art.OrderByDescending(value=>value.rect.width*value.rect.height).First();sprite.sharedMaterial=new Material(Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default"));
            var size=sprite.bounds.size;lid.transform.localScale=Vector3.one*(1.6f/Mathf.Max(size.x,size.y));lid.transform.localPosition=new Vector3(.7f,.3f,0);
            var old=RiseOn.Outline.RenderTests.ReferenceFixture.Add<Old.OutlineRenderer>(root,"RiseOn/Outline2D/OutlineRenderer");var current=root.AddComponent<RendererOutlineGroup>();current.enabled=false;
            old.Color=current.Color=new Color(1,.95f,.87f,1);old.SortingOrder=current.SortingOrder=10;old.WidthRange=current.WidthRange=new Vector2(.16f,.24f);old.OrthoRange=current.OrthoRange=new Vector2(3,10);old.ShadowDirection=current.ShadowDirection=new RiseOn.Utils.DirectionExt(300);old.ShadowEnabled=current.ShadowEnabled=true;old.ShadowColor=current.ShadowColor=new Color(0,0,0,.6f);old.ShadowDistanceRange=current.ShadowDistanceRange=new Vector2(.16f,.24f);old.ShadowSoftnessRange=current.ShadowSoftnessRange=new Vector2(.12f,.16f);
            var op=Old.OutlinePerformanceProfile.Default;op.Latency=Old.OutlineLatency.Immediate;op.Quality=Old.OutlineQuality.Fast;old.Performance=op;
            var np=OutlinePerformanceProfile.Default;np.Latency=OutlineLatency.Immediate;np.Quality=OutlineQuality.Fast;current.Performance=np;
            var members=new Renderer[]{cat.GetComponent<MeshRenderer>(),sprite};
            var mesh=cat.GetComponent<MeshFilter>().sharedMesh;
            try {
                for(var pose=0;pose<6;++pose) {
                    cat.Update(.1f);if(cat.Skeleton.Bones.Count>1)cat.Skeleton.Bones.Items[1].Rotation=pose*12;cat.Skeleton.UpdateWorldTransform();cat.LateUpdate();
                    lid.transform.localRotation=Quaternion.Euler(0,0,pose*11);sprite.flipX=(pose%2)==1;
                    camera.backgroundColor=pose%2==0?Color.white:Color.black;camera.orthographicSize=3+pose*.4f;
                    root.transform.position=new Vector3(pose*.04f,-pose*.03f,0);camera.transform.position=new Vector3(pose*.04f,0,-10);
                    current.enabled=false;old.enabled=true;old.SetTargets(members);yield return null;yield return null;
                    var expected=Read(output,Path.Combine(folder,"organiCat-old-"+pose+".png"));
                    old.enabled=false;current.enabled=true;current.SetTargets(members);yield return null;yield return null;
                    var actual=Read(output,Path.Combine(folder,"organiCat-new-"+pose+".png"));
                    var changed=expected.Where((value,index)=>!value.Equals(actual[index])).Count();
                    File.AppendAllText(Path.Combine(folder,"organiCat-pixels.txt"),"pose="+pose+", changed="+changed+"\n");Assert.AreEqual(0,changed,"Mixed real Spine/Box pose "+pose);
                }
            } finally {camera.targetTexture=null;Object.Destroy(root);Object.Destroy(cameraGo);output.Release();Object.Destroy(output);Object.Destroy(sprite.sharedMaterial);}
        }
        private static Color32[] Read(RenderTexture output,string path) {
            var previous=RenderTexture.active;RenderTexture.active=output;var texture=new Texture2D(output.width,output.height,TextureFormat.RGBA32,false);texture.ReadPixels(new Rect(0,0,output.width,output.height),0,0);texture.Apply();RenderTexture.active=previous;File.WriteAllBytes(path,texture.EncodeToPNG());var pixels=texture.GetPixels32();Object.Destroy(texture);return pixels;
        }
    }
}