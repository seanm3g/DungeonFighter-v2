"""Stage 2 of the plan-v1 fit: refits the enemy health / damage curves on DUNGEONSIM (synergy bot, retreat 0) so
hero actions per fight and HP lost per fight hit the plan targets; hero curves stay from stage 1.

usage: plan-fit-dungeonsim.py <DF.dll> <checkout> <state.json> <iterations> <clamp> [runs] [measure-only]
env PLAN / ENEMY_TEMPO as in plan-fit-fightlog.py; DMG_ONLY=1 refits enemy damage only (enemy health kept)."""
import subprocess,sys,json,os,statistics as st
from concurrent.futures import ThreadPoolExecutor
DLL,WT,STATE,ITERS,CL=sys.argv[1],sys.argv[2],sys.argv[3],int(sys.argv[4]),float(sys.argv[5])
RUNS=sys.argv[6] if len(sys.argv)>6 else '3'
ONLY=len(sys.argv)>7
src=open(os.path.join(os.path.dirname(os.path.abspath(__file__)),'plan-fit-fightlog.py')).read().split('hdr=re.compile')[0]
argv=sys.argv; sys.argv=['fit.py',DLL,WT,STATE,'0']; ns={}; exec(src,ns); sys.argv=argv
BANDS,target,write_patch=ns['BANDS'],ns['target'],ns['write_patch']
TMP=os.path.join(os.path.dirname(os.path.abspath(STATE)),'dsrun'); os.makedirs(TMP,exist_ok=True)
def run(a):
    lv,seed=a; js=os.path.join(TMP,f'L{lv}-s{seed}.json')
    if os.path.exists(js): os.remove(js)
    subprocess.run(['dotnet',DLL,'DUNGEONSIM','--patch',ns['PLAN'],'--level',str(lv),'--runs',RUNS,'--dungeons','3','--seed',str(seed),'--retreat','0','--json',js],cwd=WT,capture_output=True,text=True,errors='replace')
    if not os.path.exists(js): return lv,None
    return lv,json.load(open(js,encoding='utf-8-sig'))
def measure(seedbase):
    jobs=[(m,seedbase+i) for _,_,m in BANDS for i in range(2)]
    agg={}
    with ThreadPoolExecutor(12) as ex:
        for lv,d in ex.map(run,jobs):
            if d: agg.setdefault(lv,[]).append(d)
    M={}
    for lv,Ds in agg.items():
        F=[f for d in Ds for f in d['Fights']]
        O=[o for d in Ds for o in d['Outcomes'] if o['Class']=='all']
        dun=sum(o['Dungeons'] for o in O)
        boss=[f['FightInDungeon'] for f in F if f['BossFight']]
        M[lv]=dict(acts=st.mean(f['HeroActions'] for f in F),cost=st.mean(min(1,f['HpLost']) for f in F),hp=st.mean(f['HeroMaxHp'] for f in F),
                   eacts=st.mean(f['EnemyActions'] for f in F),fights=st.mean(boss) if boss else 0,clear=sum(o['Cleared'] for o in O)/max(1,dun),
                   died=sum(o['Died'] for o in O)/max(1,dun),win=1-st.mean(1 if f['HeroDied'] else 0 for f in F),n=len(F),dun=dun)
    return M
state=json.load(open(STATE)); state.setdefault('ds',[])
clamp=lambda x:max(1/CL,min(CL,x))
for it in range(ITERS):
    c=state['curves']; write_patch(c); M=measure(3000+100*len(state['ds']))
    rows=[]
    for _,_,m in BANDS:
        t=target(m); x=M.get(m)
        if not x: continue
        rows.append(dict(L=m,t=t,**x))
        if ONLY: continue
        fsw=clamp(t['sw']/max(x['acts'],0.5)); fc=clamp(t['cost']/max(x['cost'],0.01))
        if x['win']<0.9: fsw=min(fsw,1.0)
        c['monHp'][str(m)]*=(1.0 if os.environ.get('DMG_ONLY') else fsw); c['monDmg'][str(m)]*=fc**0.85
    state['ds'].append(rows); json.dump(state,open(STATE,'w'))
    print(f"iter {len(state['ds'])}: mean err acts {st.mean(abs(r['acts']/r['t']['sw']-1) for r in rows):.1%} cost {st.mean(abs(r['cost']/r['t']['cost']-1) for r in rows):.1%}",flush=True)
    if ONLY: break
write_patch(state['curves'])
print(" L   acts(t)       cost(t)        fights(t)    heroHP  clear  died  win/fight  n")
for r in state['ds'][-1]:
    t=r['t']; print(f"{r['L']:>3} {r['acts']:5.1f}({t['sw']:5.1f}) {r['cost']*100:5.1f}%({t['cost']*100:4.1f}%) {r['fights']:5.2f}({t['fights']:4.1f}) {r['hp']:7.0f} {r['clear']*100:5.1f}% {r['died']*100:5.1f}% {r['win']*100:5.1f}% {r['n']}")
