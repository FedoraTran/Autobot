using System;
using System.Collections.Generic;
using UnityEngine;

namespace MechFront
{
    // Sounds as client 4.9.18 plays them (AudioTools, AudioManager, AWeapon.PlayAudio, Warrior.StepAudio). The volumes are
    // those of its tables Audio and AudioGun. What the pilot does is heard flat. What happens to others hangs in the space
    // and fades evenly from one to thirty metres.
    internal sealed class FieldAudio
    {
        [Serializable] private sealed class Volume { public string name=null; public float level=0; }
        [Serializable] private sealed class Volumes { public Volume[] list=null; }
        // The client mixes at full volume for the small speaker of a phone.
        private const float Master=.5f;
        private const float Reach=30,StepReach=25;
        // The dragon and its fire carry through the whole hall.
        internal const float Hall=500;

        private readonly Transform owner;
        private readonly AudioSource effects,music,herald,status,cargo,landing,wings,blade,draw,taps;
        private AudioSource film;
        private readonly Dictionary<string,AudioClip> clips=new();
        private readonly Dictionary<string,float> volumes=new();
        private readonly List<AudioSource> voices=new();
        private readonly List<AudioSource> held=new();
        private readonly Dictionary<Mech,Feet> feet=new();
        private readonly List<Mech> gone=new();
        private float fade=1,loopIn,clock;
        // The checks listen in here.
        internal Action<string> Heard;

        public FieldAudio(Transform owner)
        {
            this.owner=owner;
            AudioListener.volume=Master;
            effects=Channel("Effects",false);
            herald=Channel("Announcer",false);
            status=Channel("Objective",true);
            cargo=Channel("Crystal",true);
            landing=Channel("Landing",false);
            wings=Channel("Dragon flight",true);
            blade=Channel("Blade",false);
            draw=Channel("Weapon draw",false);
            taps=Channel("Buttons",false);
            music=Channel("Battle music",true);
            foreach(var clip in Resources.LoadAll<AudioClip>("Combat760/Audio"))clips[clip.name]=clip;
            foreach(var row in JsonUtility.FromJson<Volumes>(Resources.Load<TextAsset>("Combat760/Sounds").text).list)volumes[row.name]=row.level;
            Level();
        }
        private AudioSource Channel(string label,bool loop)
        {
            var channel=FieldArt.Node(owner,label,Vector3.zero).gameObject.AddComponent<AudioSource>();
            channel.loop=loop;
            channel.playOnAwake=false;
            channel.spatialBlend=0;
            return channel;
        }
        // The two sliders of the options.
        internal void Level()
        {
            foreach(var source in new[]{effects,herald,status,cargo,landing,wings,blade,draw,taps})source.volume=Options.Effects;
            music.volume=Options.Music*fade;
        }
        private float Loud(string key)=>volumes.TryGetValue(key,out float level)?Mathf.Min(1,level):1;
        private AudioClip Clip(string key)
        {
            if(!clips.TryGetValue(key,out var clip))
            {
                clip=Resources.Load<AudioClip>("Archive49/Sound/"+key);
                if(!clip)throw new InvalidOperationException("Missing sound "+key);
                clips[key]=clip;
            }
            return clip;
        }
        private void Loop(AudioSource source,string key)
        {
            if(string.IsNullOrEmpty(key)){if(source.isPlaying)source.Stop();source.clip=null;return;}
            var clip=Clip(key);
            if(source.clip==clip && source.isPlaying)return;
            Heard?.Invoke("loop "+key);
            source.clip=clip;
            source.volume=Loud(key)*Options.Effects;
            source.Play();
        }

        // --- Flat sounds
        public void Play(string key,float delay=0)
        {
            Heard?.Invoke("flat "+key);
            if(delay<=0){effects.PlayOneShot(Clip(key),Loud(key));return;}
            var source=Free();
            source.spatialBlend=0;
            source.clip=Clip(key);
            source.volume=Loud(key)*Options.Effects;
            source.PlayDelayed(delay);
        }
        // One source serves the announcements that must not talk over each other: the latest one wins.
        public void Announce(string key)
        {
            Heard?.Invoke("call "+key);
            herald.clip=Clip(key);
            herald.volume=Loud(key)*Options.Effects;
            herald.Play();
        }

        // UIButtonSound: every button of the client has its clip, its volume and its pitch.
        public void Tap(string key,float level,float pitch)
        {
            Heard?.Invoke("tap "+key);
            taps.pitch=pitch;
            taps.PlayOneShot(Clip(key),level);
        }

        // --- Sounds in the space
        private AudioSource Free()
        {
            foreach(var voice in voices)if(!voice.isPlaying)return voice;
            if(voices.Count<56)
            {
                var made=Channel("Voice "+voices.Count,false);
                voices.Add(made);
                return made;
            }
            // The oldest one gives way.
            var first=voices[0];
            voices.RemoveAt(0);
            voices.Add(first);
            return first;
        }
        // The distances are metres of the original maps, a unit is the length of one here.
        public void At(string key,Vector3 at,float unit,float gain=1,float reach=Reach,bool natural=false)
        {
            var ear=Ear;
            // Out of earshot. The even fall-off has ended there.
            if(!natural && ear && (ear.position-at).sqrMagnitude>=reach*reach*unit*unit)return;
            Heard?.Invoke("near "+key);
            var source=Free();
            source.transform.position=at;
            source.spatialBlend=1;
            source.rolloffMode=natural?AudioRolloffMode.Logarithmic:AudioRolloffMode.Linear;
            source.minDistance=unit;
            source.maxDistance=reach*unit;
            source.dopplerLevel=0;
            source.clip=Clip(key);
            source.volume=Mathf.Min(1,Loud(key)*gain)*Options.Effects;
            source.Play();
        }
        private AudioListener listener;
        private Transform Ear
        {
            get
            {
                if(!listener)listener=owner.GetComponentInChildren<AudioListener>();
                return listener?listener.transform:null;
            }
        }
        public void Shot(Mech shooter,string key)
        {
            if(shooter.Pilot)Play(key);
            else At(key,shooter.LaunchPoint,shooter.Unit);
        }

        // --- Steps and skills, one pair of sources at the feet of every mech
        private sealed class Feet
        {
            public AudioSource steps,skill;
            public bool walking,aloft;
            public float next,until;
            public int jets;
        }
        private Feet Of(Mech mech)
        {
            if(feet.TryGetValue(mech,out var pair))return pair;
            AudioSource Source(string label)
            {
                var source=FieldArt.Node(mech.transform,label,Vector3.zero).gameObject.AddComponent<AudioSource>();
                source.playOnAwake=false;
                source.spatialBlend=1;
                source.rolloffMode=AudioRolloffMode.Linear;
                source.minDistance=mech.Unit;
                source.maxDistance=StepReach*mech.Unit;
                source.dopplerLevel=0;
                return source;
            }
            return feet[mech]=new Feet{steps=Source("Steps"),skill=Source("Skill sound")};
        }
        // The pilot hears the first step after one beat, the first step of others at once. A floating mech makes none.
        public void Walk(Mech mech)
        {
            var pair=Of(mech);
            // Warrior.MechaJet: every launch is heard where it happens, the own one too.
            if(pair.jets!=mech.Launches)
            {
                pair.jets=mech.Launches;
                if(mech.Alive)At("mech_jet",mech.transform.position,mech.Unit);
            }
            // Warrior.MechFloatEnd cuts the booster short. MechFadeEnd does not: the camouflage hums on for the time the
            // energy would have lasted.
            if(pair.skill.isPlaying && (!mech.Alive || clock>=pair.until || pair.aloft && !mech.Floating))
            {
                Heard?.Invoke("hush "+pair.skill.clip.name);
                pair.skill.Stop();
            }
            bool walking=mech.Alive && mech.Stride>.02f && !mech.Floating;
            if(walking && !pair.walking)pair.next=clock+(mech.Pilot?mech.Profile.Spec.stepSeconds:0);
            pair.walking=walking;
            if(!walking || clock<pair.next)return;
            pair.next=clock+Mathf.Max(.1f,mech.Profile.Spec.stepSeconds);
            string key=mech.Profile.Spec.step;
            Heard?.Invoke("step "+(mech.Pilot?"own":"other"));
            pair.steps.clip=Clip(key);
            pair.steps.volume=Loud(key)*Options.Effects;
            pair.steps.Play();
        }
        // Flight and camouflage repeat their sound for a given time, everything else is heard once.
        public void Skill(Mech mech,string key,float seconds=0)
        {
            Heard?.Invoke("skill "+key);
            var pair=Of(mech);
            var source=pair.skill;
            source.clip=Clip(key);
            source.loop=seconds>0;
            source.volume=Loud(key)*Options.Effects;
            pair.until=clock+Mathf.Max(seconds,source.clip.length);
            pair.aloft=mech.Floating;
            source.Play();
        }

        // --- Music
        public void Music(string key,bool loop=true)
        {
            fade=1;
            loopIn=0;
            music.loop=loop;
            if(string.IsNullOrEmpty(key)){music.Stop();music.clip=null;return;}
            var clip=Clip(key);
            if(music.clip==clip && music.isPlaying)return;
            Heard?.Invoke("music "+key);
            music.clip=clip;
            music.volume=Loud(key)*Options.Music;
            music.Play();
        }
        // Level.MusicRoundStart: the call to arms, the opening bars, and the loop two seconds later.
        public void OpenRound()
        {
            Announce("game_start");
            Music("bgm_intro",false);
            loopIn=2;
        }
        // Level.MusicRoundEnd: two seconds to silence.
        public void CloseRound()
        {
            loopIn=0;
            if(music.isPlaying)fade=Mathf.Min(fade,.999f);
        }
        public void Advance(float dt)
        {
            clock+=dt;
            if(loopIn>0 && (loopIn-=dt)<=0)Music("bgm_loop");
            if(fade>=1 || !music.isPlaying)return;
            fade-=dt/2;
            if(fade<=0){music.Stop();fade=1;return;}
            music.volume=Options.Music*fade;
        }

        // --- States that sound until they end
        // MechaOccupyScoreBoard.AudioByStatus: the own side takes the point, or the enemy has begun to.
        public void Status(string key)=>Loop(status,key);
        public void Carry(bool active)=>Loop(cargo,active?"crystal_on":null);
        // The wings of the dragon beat for as long as it lives. In the clearest recording they come from its side of the
        // hall, at six tenths of a flat sound.
        public void Flight(Transform dragon,float unit)
        {
            Loop(wings,dragon?"dragon_flyidle":null);
            if(!dragon)return;
            wings.transform.position=dragon.position;
            wings.spatialBlend=1;
            wings.rolloffMode=AudioRolloffMode.Linear;
            wings.minDistance=unit;
            wings.maxDistance=Hall*unit;
            wings.dopplerLevel=0;
            wings.volume=.7f*Options.Effects;
        }
        // Items/Dragon_Fake of the scene: the roar of the film hangs on the dragon, with the fall-off that the file gives it.
        public void Film(Transform dragon,float unit)
        {
            Heard?.Invoke("film dragon_show");
            film=dragon.gameObject.AddComponent<AudioSource>();
            film.clip=Clip("dragon_show");
            film.volume=Loud("dragon_show")*Options.Effects;
            film.spatialBlend=1;
            film.dopplerLevel=.4f/unit;
            film.maxDistance=400*unit;
            film.rolloffMode=AudioRolloffMode.Custom;
            film.SetCustomCurve(AudioSourceCurveType.CustomRolloff,new AnimationCurve(new Keyframe(.0001f,1,.02f,.02f),
                new Keyframe(.4188f,.7704f,-1.231f,-1.231f),new Keyframe(.6054f,.3997f,-1.881f,-1.881f),new Keyframe(1,0,-.117f,-.117f)));
            film.Play();
        }
        internal void Swing()
        {
            blade.clip=Clip("mechk_hit");
            blade.volume=Loud("mechk_hit")*Options.Effects;
            blade.Play();
        }
        public void Landing(bool active)
        {
            landing.Stop();
            if(!active)return;
            landing.clip=Clip("titan_fall");
            landing.Play();
        }
        // The gun comes up: after the start and after every tool that took its place.
        private bool replaced;
        private void Draw(SuitSpec spec)
        {
            var cue=CombatLibrary.Data.GetCue(spec.unlockWeapon);
            if(cue==null || string.IsNullOrEmpty(cue.take))return;
            draw.clip=Clip(cue.take);
            draw.volume=cue.gain*Options.Effects;
            if(cue.delay>0)draw.PlayDelayed(cue.delay);
            else draw.Play();
        }
        public void Equip(SuitSpec spec)
        {
            blade.Stop();
            replaced=false;
            Draw(spec);
        }
        public void Hands(Mech pilot,bool barrage)
        {
            bool other=barrage || pilot.BladeEquipped || pilot.UsingSkill && pilot.Profile.Spec.skillType is 2 or 3 or 6 or 7 or 8;
            if(replaced && !other)Draw(pilot.Profile.Spec);
            replaced=other;
        }

        // --- All of them
        private IEnumerable<AudioSource> All()
        {
            foreach(var source in new[]{effects,music,herald,status,cargo,landing,wings,blade,draw})yield return source;
            if(film)yield return film;
            foreach(var source in voices)yield return source;
            foreach(var pair in feet)
            {
                if(!pair.Key)continue;
                yield return pair.Value.steps;
                yield return pair.Value.skill;
            }
        }
        public void Paused(bool paused)
        {
            if(paused)
            {
                held.Clear();
                // The buttons of the pause menu are still heard.
                foreach(var source in All())if(source && source.isPlaying){source.Pause();held.Add(source);}
                return;
            }
            foreach(var source in held)if(source)source.UnPause();
            held.Clear();
        }
        // Everything but the music.
        public void Quiet()
        {
            foreach(var source in All())if(source && source!=music)source.Stop();
            status.clip=cargo.clip=wings.clip=null;
        }
        public void Stop()
        {
            Quiet();
            music.Stop();
            music.clip=null;
            fade=1;
            loopIn=0;
            // The sources of a mech vanish together with it.
            gone.Clear();
            foreach(var pair in feet)if(!pair.Key)gone.Add(pair.Key);
            foreach(var mech in gone)feet.Remove(mech);
        }
        public void Dispose(){Stop();clips.Clear();}
    }
}
