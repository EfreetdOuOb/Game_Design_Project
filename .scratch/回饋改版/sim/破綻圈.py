"""破綻圈平衡模擬（粗略模型，不是試玩）。跑法：python -X utf8 破綻圈.py
每場 5 回合、敵人每回合打 18、韌性 3。數字是每回合「傷害＋擋下的傷害」。
沒算：強化、遺物、多隻敵人、炸彈、干擾、怪物防禦、充能重抽。技能只放破綻派和幾個通用技能。"""
import math, random, statistics, sys
from multiprocessing import Pool
P={9:(3,5.5),1:(-337,339),2:(343,339.7),3:(-337.2,-321.6),4:(343.4,-321.4),5:(-315,.5),6:(315,.5),7:(0,-315),8:(0,315)}
R={k:85 if k==9 else 68.5 if k<5 else 60 for k in P}
CORNER={1,2,3,4}; SLOT=[5,6,7,8]
NEAR={1:(8,5,9),2:(8,6,9),3:(5,7,9),4:(6,7,9),5:(1,3,9,8,7),6:(2,4,9,8,7),7:(3,4,9,5,6),8:(1,2,9,5,6)}
def cross(a,b,c,d):
    def s(p,q,r):
        v=(q[0]-p[0])*(r[1]-p[1])-(q[1]-p[1])*(r[0]-p[0]); return 0 if abs(v)<.01 else (1 if v>0 else -1)
    return s(c,d,a)*s(c,d,b)<0 and s(a,b,c)*s(a,b,d)<0
def dist(p,a,b):
    dx,dy=b[0]-a[0],b[1]-a[1]; t=max(0,min(1,((p[0]-a[0])*dx+(p[1]-a[1])*dy)/(dx*dx+dy*dy)))
    return math.hypot(p[0]-a[0]-t*dx,p[1]-a[1]-t*dy)
OK={(a,b) for a in P for b in P if a!=b and all(dist(P[c],P[a],P[b])>=R[c]*.6 for c in P if c not in(a,b))}
X={(e,f) for e in OK for f in OK if cross(P[e[0]],P[e[1]],P[f[0]],P[f[1]])}
ANG={(a,b):math.degrees(math.atan2(P[a][1]-P[b][1],P[a][0]-P[b][0])) for a,b in OK}   # 從 b 看 a 在哪個方向
def through(a,b,gap,half):                      # 從 a 連進 b，有沒有穿過朝向 gap 的缺口
    return abs((ANG[a,b]-ANG[gap,b]+180)%360-180)<=half
def path(rng):
    want=rng.choice((3,4,5,6,7,8,9,9)); p=[rng.randint(1,9)]; e=[]
    while len(p)<want:
        o=[q for q in P if q not in p and (p[-1],q) in OK and not any(((p[-1],q),f) in X for f in e)]
        if not o: break
        q=rng.choice(o); e.append((p[-1],q)); p.append(q)
    return p
NEW=dict(back=20,exe=5,worse=6,light2=True); OLD=dict(back=16,exe=4,worse=4,light2=False)
EXPOSE=['易傷','虛弱','守隙','惡化','背刺','處決']; PLAIN={'易傷'}
class S:                                        # 敵人狀態
    __slots__=('v','w','wt','poise','stun','pend')
    def __init__(s): s.v=s.w=s.wt=s.pend=0; s.poise=3; s.stun=False
    def copy(s):
        n=S.__new__(S)
        for k in S.__slots__: setattr(n,k,getattr(s,k))
        return n
def run(st,p,sk,light,num,skip=-1,ring=None,mult=1.0,half=23,vul=0):
    s=st.copy(); dmg=sh=0; mid=False; pend_x=False; hit=False
    def strike(n):
        nonlocal dmg
        n=math.floor(n+.5)
        if n<=0: return
        if s.v>0: n*=2; s.v-=1
        dmg+=n
    def poise(n):
        if not s.stun and n>0:
            s.poise-=n
            if s.poise<=0: s.stun=True
    give=0
    for i,q in enumerate(p):
        if give: s.v=min(3,s.v+give); give=0      # 打中缺口：這一點生效後施加易傷
        if q==9: mid=True; continue
        if i==skip: pend_x=True; continue
        L=light==(q,i+1); m=1+L
        if pend_x: m+=1; pend_x=False
        if ring and q==ring[0] and i and through(p[i-1],q,ring[1],half): m+=mult; hit=True; give=vul
        if q in CORNER:
            if mid: sh+=math.floor(4*m+.5)
            else:
                strike(4*m); s.pend+=1
                if s.pend==3: s.pend=0; poise(1)
            continue
        k=sk[q]; kinds=(s.v>0)+(s.w>0)+s.stun; f=1+(L and num['light2'])
        if k=='易傷': s.v=min(3,s.v+1+L)
        elif k=='虛弱': strike(m); s.w=min(2,s.w+1); s.wt=max(s.wt,2*f)
        elif k=='守隙': sh+=math.floor((14 if kinds else 2)*m+.5)
        elif k=='惡化':
            hv=s.v>0; hw=s.w>0
            if kinds: strike(num['worse']*kinds*m)
            if hv: s.v=min(3,s.v+f)
            if hw: s.w=min(2,s.w+1)
        elif k=='背刺': strike((num['back'] if kinds else 2)*m)
        elif k=='處決': strike((2+num['exe']*min(5,s.v+s.w+s.stun))*m)
        elif k=='架盾': sh+=math.floor(6*m+.5)
        elif k=='突刺': strike(7*m)
        elif k=='格擋': sh+=math.floor(7*m+.5)
        elif k=='攻守': strike(5*m); sh+=math.floor(5*m+.5)
    if give: s.v=min(3,s.v+give)
    # 敵人行動
    if s.stun: saved=18; s.stun=False; s.poise=3
    else:
        a=math.floor(18*(1-.2*s.w)+.5); saved=18-max(0,a-sh)
        if sh>=a: 
            s.poise-=1
            if s.poise<=0: s.stun=True
    if s.wt: s.wt-=1
    if not s.wt: s.w=0
    s.pend=0
    return dmg+saved, dmg+saved+3*s.v+2*s.w+2*(3-s.poise)+(10 if s.stun else 0), s, hit
def battle(a):
    seed,lineup,num,mode,mult,half,avoid,tries,turns,vul=a
    rng=random.Random(seed); st=S(); tot=0; hits=0; best=0
    for _ in range(turns):
        sk=dict(zip(SLOT,rng.sample(lineup,4))); light=(rng.randint(1,8),rng.randint(2,6)); ring=None
        c=[q for q in range(1,9) if q!=light[0] and not(avoid and sk.get(q) in PLAIN)]; rq=rng.choice(c); rg=rng.choice([n for n in NEAR[rq] if (n,rq) in OK])
        paths=[path(rng) for _ in range(tries)]; u=rng.random()
        if mode=='ring': ring=(rq,rg); cand=[(p,-1) for p in paths]
        elif mode=='skip' and tries>1:
            cand=[(p,k) for p in paths for k in ([-1]+[i for i in range(len(p)-1) if p[i]!=9] if tries>50 else [-1,rng.randrange(len(p))]) if k<0 or p[k]!=9]
        else: cand=[(p,-1) for p in paths]
        r=max((run(st,p,sk,light,num,k,ring,mult,half,vul) for p,k in cand),key=lambda t:t[1])
        tot+=r[0]; hits+=r[3]; best=max(best,r[0]); st=r[2]
    return tot/turns,hits/turns,best
L6=EXPOSE+['架盾','突刺']; L4=['易傷','虛弱','背刺','處決','架盾','突刺','格擋','攻守']
if __name__=='__main__':
    print('合法線段',len(OK),' 每個點可當缺口的鄰點',{q:sum((n,q) in OK for n in NEAR[q]) for q in NEAR})
    who=(('亂畫',1,4000),('普通',12,1500),('熟練',250,240))
    with Pool() as pool:
        def row(name,lineup,num,mode,mult=1.,half=23,avoid=True,base=None,vul=0):
            out=[]
            for w,t,n in who:
                r=pool.map(battle,[(i,lineup,num,mode,mult,half,avoid,t,5,vul) for i in range(n)],chunksize=10)
                v=[x[0] for x in r]; m=statistics.mean(v); se=statistics.stdev(v)/n**.5
                out.append((m,se,statistics.mean(x[1] for x in r),statistics.mean(x[2] for x in r)))
            print(f'{name:<22}'+' | '.join(f'{w[0]} {o[0]:5.1f}±{o[1]:.1f}'+(f' {o[0]/b[0]:.2f}倍' if base else '')+(f' 中{o[2]:.0%}' if mode=="ring" else '')+f' 單筆高{o[3]:.0f}' for w,o,b in zip(who,out,base or out)),flush=True); return out
        print('\n== 對照 12/31（舊數值，舊表：亂畫25 普通40 熟練49，動作1.20倍）'); b=row('沒有動作',L6,OLD,'none'); row('舊動作 跳過',L6,OLD,'skip',base=b)
        for nm,l in (('6 個破綻＋2',L6),('4 個破綻＋4 通用',L4)):
            print('\n==',nm,'（新數值）'); b=row('沒有動作',l,NEW,'none'); row('舊動作 跳過',l,NEW,'skip',base=b)
            for m in (.5,1.,1.5,2.): row(f'缺口圈 {1+m:g} 倍',l,NEW,'ring',m,base=b)
        print('\n== 圈的細節（2 倍）與補強')
        for nm,l in (('6 個破綻＋2',L6),('4 個破綻＋4 通用',L4)):
            print('--',nm); b=row('沒有動作',l,NEW,'none')
            if l is L6:
                row('2倍 可落在易傷格',l,NEW,'ring',1.,23,False,b); row('2倍 缺口90度',l,NEW,'ring',1.,45,True,b); row('2倍 不看方向',l,NEW,'ring',1.,181,True,b)
            row('3倍 缺口90度',l,NEW,'ring',2.,45,True,b)
            row('2倍＋1層易傷',l,NEW,'ring',1.,23,True,b,1); row('2倍＋1層易傷 90度',l,NEW,'ring',1.,45,True,b,1)
