"""Stage 1 of the plan-v1 fit (Combat Rebalance Plan, 2026-12-11): fits character.healthCurve and the
enemy health / damage curves (the hero damage curve was removed 2026-12-11; hero hits are not scaled by level) to the plan's per-level targets with FIGHTLOG --gear typical, and writes
GameData/Patches/Balance/plan-v1.json. Stage 2 is Scripts/plan-fit-dungeonsim.py.

usage: plan-fit-fightlog.py <DF.dll> <checkout> <state.json> <iterations> [fights]
env: CLAMP (largest step per iteration, default 2), ENEMIES (comma list).
A missing state.json starts from bal-v99b.
env PLAN: patch name to write (default plan-v1); ENEMY_TEMPO: combat.enemyAttackTimeMultiplier to set (default: inherit)."""
import subprocess,re,sys,json,math,os,statistics as st
from concurrent.futures import ThreadPoolExecutor
DLL,WT,STATE,ITERS=sys.argv[1],sys.argv[2],sys.argv[3],int(sys.argv[4])
FIGHTS=int(sys.argv[5]) if len(sys.argv)>5 else 40
PLAN=os.environ.get('PLAN','plan-v1')
PATCH=os.path.join(WT,f'GameData/Patches/Balance/{PLAN}.json')
ENEMIES=os.environ.get("ENEMIES","Goblin,Rats,Wolf,Bear,Zombie,Wraith").split(",")
# bands: per level 1-20, then 5-level 21-25 .. 96-100 (measured at the middle)
BANDS=[(l,l,l) for l in range(1,21)]+[(a,a+4,a+2) for a in range(21,100,5)]
def S_(L): return 1/(1+math.exp(-0.1*(L-40)))
def s(L): return (S_(L)-S_(1))/(S_(100)-S_(1))
SW=[(1,8),(5,9),(10,10),(15,10.5),(20,11),(25,11.3),(30,11.7),(35,12),(40,12.3),(45,12.7),(50,13),(60,13.4),(70,13.8),(80,14.2),(90,14.6),(100,15)]
def swings(L):
    for (a,x),(b,y) in zip(SW,SW[1:]):
        if a<=L<=b: return x+(y-x)*(L-a)/(b-a)
def target(L):
    hit=5+1.1*(L-1); sw=swings(L)
    return dict(hit=hit,hp=10*hit*sw/8,sw=sw,cost=0.30+0.20*s(L),fights=2+8*s(L))
def write_patch(c):
    def bands(key): return [{"from":a,"to":b,"multiplier":round(c[key][str(m)],6)} for a,b,m in BANDS]
    def curve(key): return {"enabled":True,"baseMultiplier":1,"growthPerLevel":0,"exponent":1,"anchors":[],"bands":bands(key)}
    rooms=[]
    for a,b in [(1,20)]+[(x,x+4) for x in range(21,100,5)]:
        f=st.mean(target(L)['fights'] for L in range(a,b+1)); rooms.append({"from":a,"to":b,"multiplier":round(f/0.8*c.get('roomScale',1),3)})
    p={"base":"bal-v99b",
       "description":PLAN+" (2026-12-11): Combat Rebalance Plan. L1 hero 50 HP / 5 hit, monster 30 HP; fights 8 swings at L1 rising to 15 at L100; HP cost per fight 30% -> 50% and fights per dungeon 2 -> 10 on an S-curve (midpoint L40, k 0.1). Curves fit with FIGHTLOG typical gear. Needs the branch code (dungeonScaling.roomCountBands).",
       "character":{"playerBaseHealth":50,"healthPerLevel":15,"healthCurve":curve('heroHp')},
       "combat":dict({"minimumDamage":1},**({"enemyAttackTimeMultiplier":float(os.environ["ENEMY_TEMPO"])} if os.environ.get("ENEMY_TEMPO") else {})),
       "enemySystem":{"healthCurve":curve('monHp'),"damageCurve":curve('monDmg')},
       "dungeonScaling":{"roomCountBase":1,"maxRoomCount":13,"enemyCountPerRoom":1,"roomCountBands":rooms}}
    json.dump(p,open(PATCH,'w'),indent=1)
hdr=re.compile(r'hero HP (\d+) enemy HP (\d+)')
hit=re.compile(r'^\s*(\S.*?)\s+->\s+(\S+).*?roll\s+\d+/\s*\d+(.*?)dmg\s+(\d+)')
res=re.compile(r'=> (\w+) \| hero turns (\d+), enemy turns (\d+) \| hero dealt (\d+), took (\d+)')
def run(a):
    lv,en=a
    o=subprocess.run(['dotnet',DLL,'FIGHTLOG','--patch',PLAN,'--level',str(lv),'--enemy',en,'--gear','typical','--fights',str(FIGHTS),'--seed',str(11+lv)],capture_output=True,text=True,errors='replace',cwd=WT).stdout
    fights=[];cur=None
    for line in o.splitlines():
        m=hdr.search(line)
        if m: cur={'hhp':int(m[1]),'ehp':int(m[2]),'hd':[],'ed':[]};fights.append(cur);continue
        m=res.search(line)
        if m and cur: cur.update(win=m[1]=='WIN',ht=int(m[2]),et=int(m[3]),took=int(m[5]));continue
        m=hit.match(line)
        if m and cur and 'MISS' not in m[3]:
            d=int(m[4])
            if m[1].startswith('FundamentalsHero'): cur['hd'].append(d)
            elif m[2]=='FundamentalsHero': cur['ed'].append(d)
    return lv,[f for f in fights if 'ht' in f]
def measure():
    jobs=[(m,e) for _,_,m in BANDS for e in ENEMIES]
    out={}
    with ThreadPoolExecutor(10) as ex:
        for lv,fs in ex.map(run,jobs): out.setdefault(lv,[]).extend(fs)
    M={}
    for lv,R in out.items():
        hd=[d for r in R for d in r['hd']]; ed=[d for r in R for d in r['ed']]
        M[lv]=dict(hp=st.mean(r['hhp'] for r in R),mhp=st.mean(r['ehp'] for r in R),hit=st.mean(hd) if hd else 0.1,mhit=st.mean(ed) if ed else 0,
                   sw=st.mean(r['ht'] for r in R),msw=st.mean(r['et'] for r in R),cost=st.mean(min(r['took'],r['hhp'])/r['hhp'] for r in R),win=st.mean(r['win'] for r in R),n=len(R))
    return M
state=json.load(open(STATE)) if os.path.exists(STATE) else None
if state is None:
    base=json.load(open(os.path.join(WT,'GameData/Patches/Balance/bal-v99b.json'),encoding='utf-8-sig'))
    def at(curve,L):
        for b in curve['bands']:
            if b['from']<=L<=b['to']: return b['multiplier']
        return curve['bands'][-1]['multiplier']
    c={'heroHp':{},'monHp':{},'monDmg':{}}
    for _,_,m in BANDS:
        c['heroHp'][str(m)]=1.0
        c['monHp'][str(m)]=at(base['enemySystem']['healthCurve'],m)*0.3; c['monDmg'][str(m)]=at(base['enemySystem']['damageCurve'],m)*0.4
    state={'curves':c,'history':[]}
CL=float(os.environ.get("CLAMP","2"))
def clamp(x,lo=None,hi=None): return max(1/CL,min(CL,x))
def _old(x,lo=0.5,hi=2.0): return max(lo,min(hi,x))
for it in range(ITERS):
    c=state['curves']; write_patch(c); M=measure()
    rows=[]
    for _,_,m in BANDS:
        t=target(m); x=M[m]; k=str(m)
        fh=clamp(t['hit']/x['hit']); fhp=clamp(t['hp']/x['hp'])
        fsw=clamp(t['sw']/x['sw']); fc=clamp(t['cost']/max(x['cost'],0.01))
        c['heroHp'][k]*=fhp
        # Hero hits are not curve-scaled, so monster HP alone sets the swing count.
        c['monHp'][k]*=(min(fsw,1.0) if x['win']<0.9 else fsw); c['monDmg'][k]*=fc**0.85*fhp
        rows.append(dict(L=m,**{a:round(v,3) for a,v in x.items()},t=t))
    state['history'].append(rows); json.dump(state,open(STATE,'w'))
    err=[abs(r['sw']/r['t']['sw']-1) for r in rows]; errc=[abs(r['cost']/r['t']['cost']-1) for r in rows]; errh=[abs(r['hit']/r['t']['hit']-1) for r in rows]; errhp=[abs(r['hp']/r['t']['hp']-1) for r in rows]
    print(f"iter {len(state['history'])}: mean err swings {st.mean(err):.1%} cost {st.mean(errc):.1%} hit {st.mean(errh):.1%} hp {st.mean(errhp):.1%}",flush=True)
write_patch(state['curves'])
