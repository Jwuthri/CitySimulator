using System;
using System.IO;
using System.Collections.Generic;
using System.Security.Cryptography;
using UnityEngine;

namespace Haven
{
    internal sealed partial class HeavyRoads
    {
        // Bump when the coach envelope, steering or clearance rules change.
        const int SurveyVersion=1;
        string SurveyKey(){
            using var sha=SHA256.Create();
            using var bytes=new MemoryStream();
            using var writer=new BinaryWriter(bytes);
            writer.Write(SurveyVersion);
            writer.Write(region.world);
            writer.Write(coach.nose);writer.Write(coach.side);writer.Write(coach.height);
            writer.Write(map.first.Length);
            void Point(Vector3 p){writer.Write(p.x);writer.Write(p.y);writer.Write(p.z);}
            foreach(var s in map.spans){
                Point(s.origin);Point(s.end);
                writer.Write(s.y);writer.Write(s.rise);writer.Write(s.fall);
                writer.Write(s.half);writer.Write(s.oneWay);writer.Write(s.path);writer.Write(s.underpass);
            }
            foreach(var list in region.regions)if(list!=null)foreach(var f in list){
                if(f.type!=1)continue;
                writer.Write(f.seed);writer.Write(f.height);writer.Write(f.minHeight);
                writer.Write(f.points.Length);
                foreach(var p in f.points)Point(p);
                writer.Write(f.gantry?.Length??0);
                if(f.gantry!=null)foreach(var p in f.gantry)Point(p);
            }
            life.WriteCoachRules(writer);
            writer.Flush();bytes.Position=0;
            return Convert.ToBase64String(sha.ComputeHash(bytes));
        }
        bool ReadSurvey(CoachGraph g){
            if(region.world!=7)return false;
            string file=Path.Combine(life.surveyFolder,"Coach7.bin");
            if(!File.Exists(file))return false;
            try{
                using var reader=new BinaryReader(new MemoryStream(File.ReadAllBytes(file)));
                if(reader.ReadString()!=SurveyKey()||reader.ReadInt32()!=g.next.Length)return false;
                Vector3 Point()=>new Vector3(reader.ReadSingle(),reader.ReadSingle(),reader.ReadSingle());
                for(int e=0;e<g.next.Length;e++){
                    int count=reader.ReadInt32();
                    if(count==-1)continue;
                    if(count<0||count>g.next.Length)throw new InvalidDataException();
                    g.poses[e]=new Pose(Point(),Point());
                    var row=g.next[e]=new(count);
                    for(int i=0;i<count;i++){
                        int to=reader.ReadInt32();float cost=reader.ReadSingle();
                        if((uint)to>=g.next.Length||!(cost>=0&&cost<float.MaxValue))throw new InvalidDataException();
                        row.Add((to,cost));
                    }
                }
                Debug.Log("Coach survey loaded "+region.world);
                return true;
            }catch(IOException ex){
                Debug.LogWarning("Coach survey unavailable "+ex.Message);
                return false;
            }
        }
        void ExportSurvey(CoachGraph g){
            var args=Environment.GetCommandLineArgs();
            int slot=Array.IndexOf(args,"-exportCoachSurvey");
            if(slot<0||slot+1>=args.Length)return;
            string file=Path.Combine(args[slot+1],"Coach"+region.world+".bin");
            using var writer=new BinaryWriter(File.Create(file));
            writer.Write(SurveyKey());writer.Write(g.next.Length);
            void Point(Vector3 p){writer.Write(p.x);writer.Write(p.y);writer.Write(p.z);}
            for(int e=0;e<g.next.Length;e++){
                var row=g.next[e];writer.Write(row?.Count??-1);
                if(row==null)continue;
                Point(g.poses[e].p);Point(g.poses[e].f);
                foreach(var arc in row){writer.Write(arc.to);writer.Write(arc.metres);}
            }
        }
    }
}

