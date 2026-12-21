using System;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace LevelDesign.Editor.Tests
{
    public sealed class PipeAssemblyTests
    {
        PipeAssembly kit;
        Scene scene;
        Transform start;

        [SetUp]
        public void SetUp()
        {
            kit = new PipeAssembly();
            scene = EditorSceneManager.NewPreviewScene();
            start = ((GameObject)PrefabUtility.InstantiatePrefab(kit.Assets[0],scene)).transform;
            start.SetPositionAndRotation(new Vector3(4,3,7),Quaternion.Euler(18,42,9));
        }

        [TearDown]
        public void TearDown() => EditorSceneManager.ClosePreviewScene(scene);

        [Test]
        public void EveryInletMatchesBothEndsAtAnyRoll()
        {
            int tested=0;
            foreach(var target in PipeAssembly.Ports(start,true))
            for(int k=0;k<kit.Assets.Length;k++)
            foreach(var input in PipeAssembly.Ports(kit.Assets[k].transform,k==0))
            foreach(int angle in new[]{0,45,90,177,270})
            {
                var pose=PipeAssembly.Align(target,input,angle);
                Assert.Less(Vector3.Distance(target.Position,pose.position+pose.rotation*input.Local.position),.00001f);
                Assert.Less(Vector3.Dot(target.Forward,pose.rotation*input.Local.rotation*Vector3.forward),-.99999f);
                var up=Quaternion.AngleAxis(angle,target.Forward)*target.Rotation*Vector3.up;
                Assert.Greater(Vector3.Dot(up,pose.rotation*input.Local.rotation*Vector3.up),.99999f);
                tested++;
            }
            Assert.AreEqual(160,tested);
        }

        [Test]
        public void TeeLeavesTwoBranchesAndRejectsDuplicate()
        {
            var end=PipeAssembly.Ports(start,true)[1];
            var tee=kit.Append(end,3,2,90);
            var ports=PipeAssembly.Ports(tee,false);
            var scan=kit.Scan(scene);
            Assert.AreEqual(2,ports.Count(p=>PipeAssembly.Free(p,scan)));
            Assert.IsFalse(PipeAssembly.Free(end,scan));
            Assert.AreEqual(tee,kit.Module(tee.Find("Socket_2")));
            Assert.Throws<InvalidOperationException>(()=>kit.Append(end,0,0,0));
            Assert.AreEqual(5,kit.Scan(scene).Count);
            kit.Append(ports[0],6,0,0);
            Assert.IsFalse(PipeAssembly.Free(ports[0],kit.Scan(scene)));
        }

        [Test]
        public void StraightRunIsOneUndoStep()
        {
            var end=PipeAssembly.Ports(start,true)[1];
            var last=kit.Append(end,0,1,90,10);
            var all=kit.Scan(scene);
            Assert.AreEqual(22,all.Count);
            Assert.AreEqual(2,all.Count(p=>PipeAssembly.Free(p,all)));
            var length=start.GetComponent<MeshFilter>().sharedMesh.bounds.size.x;
            Assert.Less(Vector3.Distance(end.Position+10*length*end.Forward,PipeAssembly.Ports(last,true)[0].Position),.0001f);
            Undo.FlushUndoRecordObjects();
            Undo.PerformUndo();
            Assert.AreEqual(2,kit.Scan(scene).Count);
            Undo.PerformRedo();
            Assert.AreEqual(22,kit.Scan(scene).Count);
        }

        [Test]
        public void RotatedGroupKeepsSiblingPrefabAndResolvesCollisionChild()
        {
            var group=new GameObject("Pipeline");
            SceneManager.MoveGameObjectToScene(group,scene);
            group.transform.SetPositionAndRotation(new Vector3(1,2,3),Quaternion.Euler(53,17,41));
            start.SetParent(group.transform,false);
            var end=PipeAssembly.Ports(start,true)[1];
            var elbow=kit.Append(end,2,1,45);
            Assert.AreSame(group.transform,elbow.parent);
            Assert.AreSame(kit.Assets[2],PrefabUtility.GetCorrespondingObjectFromSource(elbow.gameObject));
            Assert.AreEqual(elbow,kit.Module(elbow.GetComponentInChildren<BoxCollider>().transform));
            var socket=PipeAssembly.Ports(elbow,false)[1];
            Assert.Less(Vector3.Distance(end.Position,socket.Position),.00001f);
            Assert.Less(Vector3.Dot(end.Forward,socket.Forward),-.99999f);
        }

        [Test]
        public void DiameterKeepsLengthAndAllInletsAligned()
        {
            start.localScale=PipeAssembly.Scale(0,.5f);
            var source=PipeAssembly.Ports(start,true)[1];
            for(int k=0;k<kit.Assets.Length;k++)
            foreach(var inlet in PipeAssembly.Ports(kit.Assets[k].transform,k==0))
            {
                var pose=PipeAssembly.Align(source,inlet,90);
                var instance=PipeAssembly.Place(kit.Assets[k],scene,null,pose,.5f,false);
                var actual=PipeAssembly.Ports(instance,k==0)[inlet.Index];
                Assert.Less(Vector3.Distance(source.Position,actual.Position),.00001f);
                Assert.AreEqual(0,instance.GetComponentsInChildren<Collider>(true).Length);
                Assert.AreEqual(k==0?1f:.5f,instance.localScale.x);
            }
        }

        [Test]
        public void ResizeOnlyConnectedBranchesAndUndo()
        {
            var separate=PipeAssembly.Place(kit.Assets[0],scene,null,new Pose(Vector3.zero,Quaternion.identity));
            var tee=kit.Append(PipeAssembly.Ports(start,true)[1],3,0,45);
            var outlets=PipeAssembly.Ports(tee,false);
            var elbow=kit.Append(outlets[1],1,0,90);
            var run=kit.Append(outlets[2],0,1,0,3);
            var before=elbow.position;
            var fixedPoint=start.position;
            kit.ConfigureLine(start,2f,null);
            Assert.AreEqual(fixedPoint,start.position);
            Assert.AreEqual(Vector3.one,separate.localScale);
            Assert.AreEqual(new Vector3(1,2,2),run.localScale);
            Assert.AreEqual(Vector3.one*2,elbow.localScale);
            var all=kit.Scan(scene);
            Assert.AreEqual(5,all.Count(p=>PipeAssembly.Free(p,all)));
            Assert.AreEqual(1,run.GetComponents<Collider>().Length);
            Undo.FlushUndoRecordObjects();
            Undo.PerformUndo();
            Assert.Less(Vector3.Distance(before,elbow.position),.00001f);
            Assert.AreEqual(Vector3.one,tee.localScale);
        }

        [Test]
        public void CollidersCanBeRemovedAndRestoredOnInstances()
        {
            var bend=kit.Append(PipeAssembly.Ports(start,true)[1],1,0,0,1,false);
            Assert.IsEmpty(bend.GetComponentsInChildren<Collider>(true));
            for(int i=0;i<2;i++)
            {
                kit.ConfigureLine(start,null,true);
                Assert.AreEqual(4,bend.GetComponentsInChildren<BoxCollider>(true).Length);
                Assert.AreEqual(1,start.GetComponents<BoxCollider>().Length);
                kit.ConfigureLine(start,null,false);
                Assert.IsEmpty(bend.GetComponentsInChildren<Collider>(true));
                Assert.IsEmpty(start.GetComponents<Collider>());
            }
            Assert.AreEqual(4,kit.Assets[1].GetComponentsInChildren<BoxCollider>(true).Length);
            Assert.IsEmpty(kit.Assets[0].GetComponents<Collider>());
        }

        [Test]
        public void ColliderToggleUndoesAsOneOperation()
        {
            var tee=kit.Append(PipeAssembly.Ports(start,true)[1],3,0,0,1,false);
            kit.ConfigureLine(tee,null,true);
            Undo.FlushUndoRecordObjects();
            Undo.PerformUndo();
            Assert.IsEmpty(start.GetComponents<Collider>());
            Assert.IsEmpty(tee.GetComponentsInChildren<Collider>(true));
            Undo.PerformRedo();
            Assert.AreEqual(1,start.GetComponents<Collider>().Length);
            Assert.AreEqual(2,tee.GetComponentsInChildren<Collider>(true).Length);
        }

        [Test]
        public void ScaledPipeIsRejected()
        {
            start.localScale=Vector3.one*2;
            Assert.Throws<InvalidOperationException>(()=>kit.Append(PipeAssembly.Ports(start,true)[1],1,0,0));
            Assert.AreEqual(2,kit.Scan(scene).Count);
        }
    }
}
