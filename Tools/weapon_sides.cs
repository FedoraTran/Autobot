using System;using System.Linq;using System.IO;using System.Collections.Generic;using System.Reflection;using UnityEngine;using UnityEngine.Rendering;using MechFront;
// Draws weapons from the side for draw_weapon_icons.py. Run it in a playing editor ("unity command script eval --file").
var field=UnityEngine.Object.FindAnyObjectByType<FieldGame>();var asm=field.GetType().Assembly;
BindingFlags flags=BindingFlags.Instance|BindingFlags.Static|BindingFlags.Public|BindingFlags.NonPublic;
object Get(object o,string k){var t=o.GetType();var f=t.GetField(k,flags);return f!=null?f.GetValue(o):t.GetProperty(k,flags).GetValue(o);}
var art=Get(field,"art");var armory=Get(art,"Armory");
var held=armory.GetType().GetMethod("Held",flags);
var root=new GameObject("Icon studio").transform;root.position=new Vector3(0,-500,0);
var cam=new GameObject("Icon camera").AddComponent<Camera>();cam.enabled=false;cam.orthographic=true;cam.nearClipPlane=.01f;cam.farClipPlane=100;cam.clearFlags=CameraClearFlags.SolidColor;
var log=new List<string>();
int W=1560,H=660;
var output=Directory.CreateDirectory("Build/WeaponSides").FullName;
try{
foreach(var name in new[]{"RW_Shotgun_A0","RW_Howitzer_A0","RW_JiaNongPao120_A0","RW_Dao01_A0"})for(int g=1;g<=3;g++)
{
 var args=new object[]{root,name+g,null};
 var node=(Transform)held.Invoke(armory,args);
 var mesh=node.GetComponent<MeshFilter>().sharedMesh;var r=node.GetComponent<MeshRenderer>();
 log.Add($"{name+g} tris {mesh.triangles.Length/3} mesh bounds {mesh.bounds.size:0.00} world {r.bounds.size:0.00} at {r.bounds.center-root.position:0.00} muzzle {((Transform)args[2]).position-root.position:0.00}");
 var b=r.bounds;bool sword=name.Contains("Dao");
  Vector3 right=sword?Vector3.forward:Vector3.left,up=sword?Vector3.right:Vector3.forward,ahead=Vector3.Cross(right,up);
  var block=new MaterialPropertyBlock();var light=up*.42f-ahead*.30f;
  var row=new Vector4(light.x,light.y,light.z,.62f);
  block.SetVectorArray("_Probe",new[]{row,row,row,Vector4.zero,Vector4.zero,Vector4.zero,Vector4.zero});
  r.SetPropertyBlock(block);
  cam.transform.position=b.center-ahead*20;cam.transform.rotation=Quaternion.LookRotation(ahead,up);
  cam.orthographicSize=(sword?b.size.z:b.size.x)*.55f*H/W;
  for(int k=0;k<2;k++)
  {
   var rt=RenderTexture.GetTemporary(W,H,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB,8);
   cam.backgroundColor=k==0?Color.black:Color.white;cam.targetTexture=rt;cam.Render();
   RenderTexture.active=rt;var pic=new Texture2D(W,H,TextureFormat.RGB24,false);pic.ReadPixels(new Rect(0,0,W,H),0,0);pic.Apply();
   RenderTexture.active=null;cam.targetTexture=null;RenderTexture.ReleaseTemporary(rt);
   File.WriteAllBytes(Path.Combine(output,$"{name}{g}_{k}.png"),pic.EncodeToPNG());UnityEngine.Object.Destroy(pic);
 }
 UnityEngine.Object.DestroyImmediate(node.gameObject);
}
}finally{UnityEngine.Object.Destroy(root.gameObject);UnityEngine.Object.Destroy(cam.gameObject);}
return string.Join("\n",log);
