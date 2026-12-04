var type=System.AppDomain.CurrentDomain.GetAssemblies().Select(a=>a.GetType("Game.UI.MenuCameraMotion")).FirstOrDefault(t=>t!=null);
if(type==null) return "FAIL: idle camera motion sampler missing";
var sample=type.GetMethod("Sample");
var a=(UnityEngine.Vector3)sample.Invoke(null,new object[]{0f,1f});
var b=(UnityEngine.Vector3)sample.Invoke(null,new object[]{1f,1f});
var repeat=(UnityEngine.Vector3)sample.Invoke(null,new object[]{1f,1f});
if(a==b || b!=repeat) throw new System.Exception("Motion must vary over time and remain deterministic");
for(int i=0;i<100;i++) {
 var value=(UnityEngine.Vector3)sample.Invoke(null,new object[]{i*0.1f,1.2f});
 if(UnityEngine.Mathf.Abs(value.x)>1f || UnityEngine.Mathf.Abs(value.y)>1f || UnityEngine.Mathf.Abs(value.z)>1f) throw new System.Exception("Noise outside configured amplitude");
}
return "PASS: time-varying deterministic motion bounded to configured amplitude";
