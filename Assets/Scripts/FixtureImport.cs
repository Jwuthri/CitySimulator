using System;
using System.IO;
using UnityEngine;

namespace Haven
{
    [Serializable]
    public sealed class HomeFixture
    {
        public string home,away,date;
        public int minute,day,lot;
        internal bool Valid=>!string.IsNullOrWhiteSpace(home)&&!string.IsNullOrWhiteSpace(away)&&
            home.Length<=12&&away.Length<=12&&minute>=540&&minute<=1200&&
            DateTime.TryParseExact(date,"yyyy-MM-dd",System.Globalization.CultureInfo.InvariantCulture,
                System.Globalization.DateTimeStyles.None,out _);
    }

    public sealed partial class CityState { public HomeFixture fixture; }

    public sealed partial class Mayor
    {
        void ScheduleFixture(string json,int lot){
            var f=JsonUtility.FromJson<HomeFixture>(json);
            if(f==null||!f.Valid)throw new InvalidDataException();
            f.day=wallet.Day+1;f.lot=lot;
            wallet.fixture=f;
            sim.Refresh();
        }

        void FixtureControl(VenueEvent e,float x,float y){
            var r=R(x,y,316,30);
            if(e.fixture!=null){
                Txt(r,"Fixture "+e.fixture.date+"   ·   Simulated play",13,Muted,true,1);
                return;
            }
            if(r.Contains(mouseUI))tip="Load fixture.json for tomorrow · one stadium per city";
            if(!Button(r,"Import next fixture"))return;
            if(wallet.fixture!=null&&wallet.fixture.day>=wallet.Day&&wallet.fixture.Valid){
                Notify("Another stadium has a fixture booked");return;
            }
            if(e.Today&&localTime*60<e.End+120){Notify("Wait until today's fans have gone home");return;}
            string path=Path.Combine(Application.persistentDataPath,"fixture.json");
            if(!File.Exists(path)){Notify("Run Tools/fixture.py first to import a game");return;}
            try{
                if(new FileInfo(path).Length>4096)throw new InvalidDataException();
                ScheduleFixture(File.ReadAllText(path),e.lot);
                Notify("Booked tomorrow at "+ClockText(wallet.fixture.minute));
            }catch(Exception ex)when(ex is IOException||ex is ArgumentException||ex is UnauthorizedAccessException||ex is InvalidDataException){
                Notify("Check fixture.json · kickoff must be 09:00 to 20:00");
            }
        }
    }
}
