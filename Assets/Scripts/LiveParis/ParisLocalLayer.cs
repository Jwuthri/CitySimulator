using System;
using System.Collections.Generic;
using UnityEngine;

namespace Haven
{
    // One loaded dataset per activity. Positions are stable throughout the session.
    internal abstract class ParisLocalLayer : IDisposable
    {
        internal CitySim city;
        internal bool policy;
        internal readonly List<Vector3> points=new();
        internal readonly Dictionary<int,int> pressure=new();
        internal string source,edition,status,action,effect;
        internal int daily;
        internal string title,summary,line1,line2,line3;
        internal abstract void Load(string folder);
        internal abstract void Tick(int minute,double utc,float temperature,float rain,bool online);
        internal abstract void Describe(int index);
        internal abstract void Check(Action<bool,string> check);
        public virtual void Dispose(){}
    }
}
