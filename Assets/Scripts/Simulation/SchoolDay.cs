using Unity.Mathematics;

namespace Haven {
    // Count enrolment at the accepting school and refusals at the primary only.
    internal readonly struct SchoolDay {
        internal readonly int rated,funded,staffed,enrolled,present,capacity,waiting;
        internal SchoolDay(Tile t,Operations r){
            rated=Catalog.Posts(t)*Catalog.PupilsPerTeacher;
            funded=Catalog.JobCapacity(t)*Catalog.PupilsPerTeacher;
            staffed=r.Crew.Hired*Catalog.PupilsPerTeacher;
            enrolled=r.Enrollment;present=r.Today.Attendance;
            waiting=r.TurnedAway;capacity=math.max(0,r.Instruction);
        }
        internal int Care=>enrolled-present;
        internal int Delivered=>math.min(present,capacity);
        internal int Short=>present-Delivered;
        internal string Rate=>present==0?"—":$"{100L*Delivered/present}%";

        // Every attendee receives the same fraction. Round once to 1/65536 day.
        internal static int Share(in Operations r){
            int n=r.Today.Attendance;
            return n<=0?0:(int)(((long)math.clamp(r.Instruction,0,n)*Career.Unit+n/2)/n);
        }
        // Same attendees, before any displaced pupils or new admissions.
        internal int LessonChange(Workforce crew,int outputChange){
            int after=math.max(0,crew.Output+outputChange)*Catalog.PupilsPerTeacher/100;
            return math.min(present,after)-Delivered;
        }
        internal string Advice(Tile t,Workforce crew){
            if(t.build>0)return "Under construction · check again at opening";
            if(!t.connected||!t.power||!t.water)return "Restore "+(!t.connected?"road access":!t.power?"power":"water");
            if(Short>0){
                int worst=0;string why="Output · review shifts";
                void Loss(int value,string note){if(value>worst){worst=value;why=note;}}
                Loss(crew.Absent*100,"Absent teacher · arrange cover");
                Loss(crew.TrainingLoss,"Inexperience · train staff");
                Loss(crew.FatigueLoss,"Fatigue · check workloads");
                Loss(crew.PayLoss,"Low pay · review wages");
                Loss(crew.MoraleLoss,"Morale · review conditions");
                Loss(crew.CourseLoss,"In training · allow time");
                return why;
            }
            if(waiting>0||funded==0){
                if(Catalog.Independent(t)&&enrolled<staffed)return "Tuition · check admissions";
                if(staffed<funded)return "Vacancies · recruit a teacher";
                if(funded<rated)return "Budget · fund posts and hire";
                return t.quality<3?"Full · expand and recruit":"Full · compare a second site";
            }
            return Care>0?"Medical leave · check care":present==0?"No attendees · check catchment":"All present pupils covered";
        }
    }

    internal struct PupilCount {
        internal int children,waiting,outside,care,present,delivered;
        internal long units;
        internal int Percent=>children==0?0:(int)(100*units/(children*(long)Career.Unit));
    }

    public sealed partial class CitySim {
        internal int PrimarySchool(int home)=>sites[home].SchoolId;
        internal PupilCount HomeLessons(int home){
            var p=new PupilCount();
            for(int i=0;TryResident(home,i,out var c);i++){
                if(c.Age<6||c.Age>=18)continue;
                p.children++;
                if(c.School<0){if(PrimarySchool(home)<0)p.outside++;else p.waiting++;}
                else if(c.ClinicLot>=0)p.care++;
                else{p.present++;p.units+=SchoolDay.Share(Report(c.School));}
            }
            return p;
        }
        int lessonRevision=-1;
        PupilCount lessons;
        internal PupilCount CityLessons(){
            if(lessonRevision==Revision)return lessons;
            var p=new PupilCount{children=Stats.SchoolAge};
            for(int i=0;i<BuildingCount;i++){
                int id=BuildingId(i);
                if(Tiles[id].kind!=Kind.School)continue;
                var d=new SchoolDay(Tiles[id],Report(id));
                p.present+=d.present;p.delivered+=d.Delivered;p.waiting+=d.waiting;p.care+=d.Care;
            }
            p.outside=p.children-p.present-p.care-p.waiting;
            lessonRevision=Revision;
            return lessons=p;
        }
    }
}
