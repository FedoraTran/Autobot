using System.Collections.Generic;
using UnityEngine;

namespace MechFront
{
    internal sealed class BaseObjective
    {
        internal sealed class Base
        {
            public readonly Team Side;
            public readonly Vector3 Home;
            public readonly Transform Crystal;
            public Mech Carrier;
            public Transform Shard;
            public int Score;
            // Relay: seconds of collecting so far, and seconds until the mech that dropped the crystal may take it again.
            public float Progress,Lock;
            public Mech Dropper;
            // Seconds until the victims see who carries their crystal.
            public float Veil;
            public bool Marked=>Carrier==null || Veil<=0;
            public bool Fallen;
            public bool Safe=>Carrier==null && !Fallen;
            // Hunt: the share of the base the rivals have taken, and the seconds since the last of them stood on it.
            public float Taken,Idle;
            public bool Contested;
            // Rival mechs on the pad.
            public int Visitors;
            // The attackers are gaining on this base right now.
            public bool Draining;
            public Mech Picker;
            public Base(FieldArt art,Arena arena,Team side,bool relay)
            {
                Side=side;
                Home=arena.Home(side);
                Crystal=FieldArt.Node(arena.Root,"Energy crystal",Home+Vector3.up*1.7f);
                if(!relay)return;
                bool friendly=side==Team.Blue;
                var stone=GameObject.CreatePrimitive(PrimitiveType.Quad);
                stone.GetComponent<Collider>().enabled=false;
                Shard=stone.transform;
                Shard.name="Crystal cluster";
                Shard.SetParent(Crystal,false);
                Shard.localScale=new Vector3(1.11f,1.45f,1);
                var renderer=stone.GetComponent<MeshRenderer>();
                renderer.sharedMaterial=art.Models.Paint("Combat760/UI/icon_crystal",.87f,true);
                renderer.sharedMaterial.mainTexture.wrapMode=TextureWrapMode.Clamp;
                var tint=new MaterialPropertyBlock();
                tint.SetColor("_Tint",friendly?new Color(.68f,1.2f,.83f):new Color(1.35f,.58f,.49f));
                renderer.SetPropertyBlock(tint);
                renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            }

            public void Reset()
            {
                Carrier=null;
                Picker=null;
                Fallen=false;
                Progress=Lock=Veil=0;
                Dropper=null;
                Crystal.gameObject.SetActive(true);
                Crystal.position=Home+Vector3.up*1.7f;
            }
        }
        // Both pedestals stay empty for this long after a score.
        public float Refresh {get;private set;}
        private List<Mech> crew;
        private bool grabbing;

        public readonly Base Blue,Amber;
        private readonly bool relay;
        private readonly Arena arena;
        public BaseObjective(FieldArt art,Arena arena,bool relay)
        {
            this.arena=arena;
            this.relay=relay;
            Blue=new Base(art,arena,Team.Blue,relay);
            Amber=new Base(art,arena,Team.Amber,relay);
            if(!relay)
            {
                Blue.Crystal.gameObject.SetActive(false);
                Amber.Crystal.gameObject.SetActive(false);
            }
        }
        internal string Instructions(Mech pilot)
        {
            // The countdown appears five seconds after a score.
            if(Refresh>0)return Refresh<=pilot.Rule.CTF_Reload-pilot.Rule.CTF_Reload_Wait?$"Crystal will be refreshed in {Mathf.CeilToInt(Refresh)} seconds.":"";
            var site=pilot.Team==Team.Blue?Amber:Blue;
            var home=site==Amber?Blue:Amber;
            return site.Carrier==pilot && !home.Safe && arena.Covers(home.Home,pilot.transform.position)?"Taking Ally's Crystal First":"";
        }
        internal bool Carrying(Mech m)=>Blue.Carrier==m || Amber.Carrier==m;
        // How far the base in the greater danger is lost.
        internal float Threat=>relay?0:Mathf.Max(Blue.Taken,Amber.Taken);
        internal Vector3 Target(Mech m)
        {
            Base friendly=m.Team==Team.Blue?Blue:Amber;
            Base enemy=friendly==Blue?Amber:Blue;
            if(!relay)
            {
                // Whoever is on the own half turns back as soon as a rival stands on the base.
                Vector3 here=m.transform.position;
                return friendly.Visitors>0 && (friendly.Home-here).sqrMagnitude<(enemy.Home-here).sqrMagnitude?friendly.Home:enemy.Home;
            }
            if(enemy.Carrier==m)return friendly.Home;
            if(Refresh>0)return crew!=null && crew.IndexOf(m)%2==0?friendly.Home:enemy.Home;
            Vector3 prize=enemy.Carrier?enemy.Carrier.transform.position:enemy.Fallen?enemy.Crystal.position:enemy.Home;
            if(friendly.Safe)return prize;
            // Whoever is closer to the missing crystal goes after it. The others press the attack.
            Vector3 at=m.transform.position,lost=friendly.Carrier?friendly.Carrier.transform.position:friendly.Crystal.position;
            return enemy.Carrier || (lost-at).sqrMagnitude<(prize-at).sqrMagnitude?lost:prize;
        }
        // The pedestal has its own ten-metre trigger. A fallen crystal must be touched.
        private bool InReach(Base site,Mech m)=>site.Fallen?Near(m.transform.position,site.Crystal.position,3):
            arena.Covers(site.Home,m.transform.position);

        // MechaManager.GetVernier: how far a crystal is on its way to the other base, by the squares of both distances. The mark
        // rests exactly in the hexagon of its base. The height at which the crystal floats does not count.
        internal float Way(Base site)
        {
            Vector3 at=site.Carrier?site.Carrier.transform.position:site.Crystal.position,own=site.Home-at,other=(site==Blue?Amber:Blue).Home-at;
            own.y=other.y=0;
            return own.sqrMagnitude/Mathf.Max(.001f,own.sqrMagnitude+other.sqrMagnitude);
        }
        // The interface offers the rival crystal as long as the pilot touches it.
        internal bool Offered(Mech m)
        {
            var prize=m.Team==Team.Blue?Amber:Blue;
            return relay && Refresh<=0 && m.Alive && prize.Carrier==null && InReach(prize,m);
        }

        internal Verdict Advance(List<Mech> units,float dt,bool expired,FieldGame game)
        {
            crew=units;
            if(Refresh>0 && (Refresh-=dt)<=0)
            {
                Refresh=0;
                Blue.Reset();
                Amber.Reset();
                game.Announce("Crystal has been refreshed from both camp.");
            }
            Step(Blue,Amber,units,dt,game);
            Step(Amber,Blue,units,dt,game);
            if (!relay)
                return Blue.Taken>=1 || Amber.Taken>=1 ? ControlRules.Compare(Amber.Taken,Blue.Taken) : Verdict.InProgress;
            if(Blue.Score>=game.Rule.CTF_Goal || Amber.Score>=game.Rule.CTF_Goal || expired) return ControlRules.Compare(Blue.Score,Amber.Score);
            return Verdict.InProgress;
        }
        internal void ResetRound()
        {
            foreach(var side in new[]{Blue,Amber}){side.Taken=side.Idle=side.Visitors=0;side.Contested=side.Draining=false;}
        }
        private static bool Near(Vector3 a,Vector3 b,float range)
        {
            a.y=b.y=0;
            return (a-b).sqrMagnitude<=range*range;
        }
        private void Step(Base site,Base foe,List<Mech> units,float dt,FieldGame game)
        {
            if(relay)
            {
                site.Shard.rotation=game.View.transform.rotation;
                site.Shard.localPosition=Vector3.up*(.09f*Mathf.Sin(game.PlayTime*2.5f));
            }
            if(!relay)
            {
                var law=game.Rule;
                int attackers=0,working=0,defenders=0;
                foreach (var m in units)
                {
                    if(!m.Alive || !arena.Covers(site.Home,m.transform.position))continue;
                    if(m.Team==site.Side)defenders++;
                    else {attackers++;if(m.HitAge>=law.Hit_pause)working++;}
                }
                site.Contested=attackers>0 && defenders>0;
                site.Visitors=attackers;
                // An abandoned base is whole again at one blow once Savetime is over (youtube kSi41XHikEQ, 1:42).
                if(attackers>0)site.Idle=0;
                else if((site.Idle+=dt)>law.Savetime)site.Taken=0;
                site.Draining=working>0 && defenders==0;
                if(site.Draining)site.Taken=Mathf.Min(1,site.Taken+dt*ControlRules.Speed(law,working));
                return;
            }
            if(Refresh>0)return;
            var rule=game.Rule;
            bool ours=site.Side==Team.Blue;
            site.Lock-=dt;
            site.Veil-=dt;
            if(site.Carrier!=null)
            {
                Mech runner=site.Carrier;
                if(!runner.Alive || runner.DropsCrystal || runner.Pilot && Input.GetKeyDown(KeyCode.E))
                {
                    runner.Carry(false);
                    site.Carrier=null;
                    site.Fallen=true;
                    site.Lock=rule.CTF_SaveTime;
                    site.Dropper=runner;
                    site.Crystal.position=Arena.Below(runner.transform.position)+Vector3.up*1.6f;
                    game.Announce(ours?"Ally's Crystal Dropped":"Enemy's Crystal Dropped");
                    return;
                }
                site.Crystal.position=runner.Eye+Vector3.up*1.58f;
                // Matches score the moment the carrier reaches its pedestal, but only while its own crystal is there.
                if(!foe.Safe || !arena.Covers(foe.Home,runner.transform.position))return;
                runner.Carry(false);
                foe.Score++;
                runner.Objective+=FieldGame.CarrierPoints;
                game.Award(runner.Team==Team.Blue?Verdict.Victory:Verdict.Defeat,FieldGame.SharePoints);
                Refresh=rule.CTF_Reload;
                foreach(var side in new[]{Blue,Amber})
                {
                    side.Reset();
                    side.Crystal.gameObject.SetActive(false);
                }
                game.Sound(ours?"round_lose":"round_win");
                game.Trophy(!ours);
                return;
            }
            Mech candidate=null;
            foreach(var m in units)
            {
                if(!m.Alive || !InReach(site,m))continue;
                if(m.Team==site.Side)
                {
                    if(!site.Fallen)continue;
                    // Friendly contact sends the crystal home at once, without the lock that stops the enemy.
                    site.Reset();
                    m.Objective+=FieldGame.ReturnPoints;
                    if(ours)game.Announce(m.Nick+" has sent Ally's Crystal back.");
                    game.Sound(ours?"our_back":"their_back");
                    return;
                }
                bool barred=site.Lock>0 && site.Dropper==m;
                if(m.Pilot)
                {
                    // The button has to be held for the whole second. Pressing it shuts a running skill down.
                    if(Input.GetKeyDown(KeyCode.E))
                    {
                        if(barred)game.Announce("Unable to pick Crystal now, please wait");
                        else {grabbing=true;m.StopSkill();}
                    }
                    if(!Input.GetKey(KeyCode.E))grabbing=false;
                    if(!grabbing)continue;
                }
                if(!barred && !m.DropsCrystal && (candidate==null || m.Pilot))candidate=m;
            }
            // Leaving the trigger starts the collection over.
            if(site.Picker!=candidate)site.Progress=0;
            if(site.Picker && site.Picker.Pilot && candidate!=site.Picker)grabbing=false;
            site.Picker=candidate;
            if(candidate==null)return;
            site.Progress+=dt;
            if(site.Progress<rule.CTF_PickTime)return;
            site.Reset();
            site.Carrier=candidate;
            site.Veil=rule.CTF_ShowDelay;
            candidate.Carry(true);
            grabbing=false;
            game.Announce(ours?"Ally's Crystal has been taken":candidate.Nick+" has taken Enemy's Crystal.");
            game.Sound(ours?"our_lost":"their_lost");
        }
    }
}
