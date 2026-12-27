"""Compile the local loadout choices from MechLevel, MechWeapon, Shop and Item."""

def workshop(tables,idx,roster,suit):
    fits,plans,goods=[],[],[]
    mech=idx['Mech']
    offers=[r for r in tables['Shop'] if r['mech'] in (12,14) and r['visible']]
    packs={mech[s['id']]['materialsPackID']:s['id'] for s in roster}
    packs.update({100091:10001,100092:11101,100093:12001})
    items=idx['Item']
    for base in roster:
        mid=base['id']
        m=mech[mid]
        levels=sorted((r for r in tables['MechLevel'] if r['mechId']==mid),key=lambda x:x['level'])
        assert [l['level'] for l in levels]==list(range(1,31))
        levelsOut=[]
        parts={}
        for level in levels:
            for part in level['unlockPartsId']:
                data=idx['MechParts'][part]
                parts[data['position']]=data
            assert len(parts)==9
            stats={field:sum(p[field][0] for p in parts.values()) for field in
                   'hp armor velocity_base maxEn enRecover legProtect weaponProtect repairSpeed'.split()}
            levelsOut.append(dict(level=level['level'],xp=level['needExp'],parts=[p['id'] for p in parts.values()],**stats))
        plans.append(dict(id=mid,levels=levelsOut,**{k:m[k] for k in ('generation','needLevel','needItem','needItemNum','needEp','needGem','height','radius','materialsPackID')}))
        weapons=[(l['unlockWeapon'],l['level'],False) for l in levels if l['unlockWeapon']]
        for offer in offers:
            if offer['mech']!=12: continue
            w=idx['MechWeapon'][offer['itemId']]
            if m['type'] in w['mechType'] and m['generation'] in w['mechGeneration']:
                weapons.append((w['id'],w['unlockLevel'],True))
        for w,wl,paid in weapons:
            for skill in levels:
                if skill['unlockSkill']:
                    fits.append(suit(mid,w,skill['unlockSkill'],wl,skill['level'],paid))
    xp={r['itemId']:r['expVal'] for r in tables['MechExpBag']}
    offersById={r['itemId']:r for r in offers}
    ids=sorted(set(offersById)|{x for p in plans for x in p['needItem']})
    for i in ids:
        offer=offersById.get(i,{})
        pack=packs.get(i,0)
        item=items[i]
        name=item['name'].replace('Ⅰ','I').replace('Ⅱ','II').strip()
        cat=3 if offer.get('mech')==12 else 2 if pack else 1 if i in xp else 0
        good=dict(id=i,name=name,category=cat,art=item['spriteName'].lower(),gold=offer.get('gold',0),
                  gems=offer.get('gem',0),shop=offer.get('id',0),count=offer.get('subCount',1),xp=xp.get(i,0),
                  ep=idx['MechMaterial'].get(i,{}).get('exchangePoint',0))
        if cat==3:
            gun=idx['MechWeapon'][i]
            good.update(tier=gun['mechType'][0],gen=min(gun['mechGeneration']),required=gun['unlockLevel'])
        if pack:
            m=mech[pack]
            n=3 if 100091<=i<=100093 else len(m['needItem'])
            good.update(contents=m['needItem'][:n],amounts=m['needItemNum'][:n])
        goods.append(good)
    print(len(fits),'compatible combinations,',len(offers),'shop records,',len(plans),'plans')
    return dict(fits=fits,plans=plans,goods=goods)
