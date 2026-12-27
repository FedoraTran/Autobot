using System;
using System.Collections.Generic;
using UnityEngine;

namespace MechFront
{
#pragma warning disable 0649
    [Serializable] internal sealed class CoreChip
    {
        public int id,source,level,hp,armor,maxEn,enRecover,defence,rebuild,repairSpeed;
        public float jetrefresh;
        public string name,art;
        internal string Effect=>hp>0?"HP +"+hp:armor>0?"Armor +"+armor:
            maxEn>0?"Energy +"+maxEn:enRecover>0?"Energy regen +"+enRecover:
            repairSpeed>0?"Repair speed +"+repairSpeed:defence>0?"Thickness +"+defence:
            jetrefresh>0?$"Jet delay -{jetrefresh:0.##}s":"After battle repair +"+rebuild;
    }
#pragma warning restore 0649

    internal sealed partial class HangarProfile
    {
        public int[] coreSockets=new int[3];
        internal bool CoreReady(CoreChip chip)
        {
            if(chip==null)return false;
            int mech=chip.source/2;
            return Record(mech)>chip.source || (Record(mech)==chip.source && Level(mech)>=chip.level);
        }
        internal IEnumerable<CoreChip> InstalledCores()
        {
            foreach(var chip in UpgradeGear.All.cores)
                if(Array.IndexOf(coreSockets,chip.id)>=0 && CoreReady(chip))yield return chip;
        }
        private void ApplyCores(SuitSpec spec)
        {
            foreach(var chip in InstalledCores())
            {
                spec.hp+=chip.hp;
                spec.armor+=chip.armor;
                spec.maxEn+=chip.maxEn;
                spec.enRecover+=chip.enRecover;
                spec.extraDefence+=chip.defence;
                spec.repairSpeed+=chip.repairSpeed;
                spec.jetDelay=Mathf.Max(.1f,spec.jetDelay-chip.jetrefresh);
            }
        }
        internal bool ToggleChip(int id,int index)
        {
            var sockets=Sockets(index);
            int slot=Array.IndexOf(sockets,id);
            if(slot>=0)sockets[slot]=0;
            else
            {
                slot=Array.IndexOf(sockets,0);
                if(slot<0 || !CoreReady(Array.Find(UpgradeGear.All.cores,x=>x.id==id)))return false;
                sockets[slot]=id;
            }
            Save();
            return true;
        }
        internal void QuickInstall(int index)
        {
            var sockets=Sockets(index);
            foreach(var chip in UpgradeGear.All.cores)
            {
                int slot=Array.IndexOf(sockets,0);
                if(slot<0)break;
                if(CoreReady(chip) && Array.IndexOf(sockets,chip.id)<0)
                {
                    sockets[slot]=chip.id;
                    }
            }
            Save();
        }
    }
}
