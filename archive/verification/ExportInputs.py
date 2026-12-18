"""One-time archived reference export. Emits geometry, loads and ordering, never response data."""
import os,sys,json,hashlib,inspect
from pathlib import Path
root=Path(__file__).resolve().parents[1]/'development'
sys.path.insert(0,str(root))
from backend.fem import analysis
import scipy.sparse.linalg as sl
target=Path(__file__).resolve().parent/'local'
target.mkdir(exist_ok=True)
source=root/'examples/TTS_NSS.$et'
original=sl.splu
def capture(matrix,*a,**kw):
    stack=inspect.currentframe().f_back
    while stack and stack.f_code is not analysis.main.__code__:stack=stack.f_back
    if not stack or 'nodal_mass' not in stack.f_locals:return original(matrix,*a,**kw)
    d=stack.f_locals
    assert not d['mpc'] and matrix.shape[0]==len(d['free'])
    # Ordering on the connectivity pattern only.
    pattern=matrix.copy()
    pattern.data[:]=1
    pattern.setdiag(matrix.shape[0])
    order=original(pattern,permc_spec="MMD_AT_PLUS_A",diag_pivot_thresh=0,options={"SymmetricMode":True}).perm_c
    eq=[-1]*(6*len(d['xyz']))
    for i,j in enumerate(d['free']):eq[j]=int(order[i])
    assert not d['gravity'].reshape(-1,6)[:,[0,1,3,4,5]].any()
    out=dict(sourceHash=hashlib.sha256(source.read_bytes()).hexdigest(),coordinates=d['xyz'].tolist(),
        keys=d['original_keys'],eq=eq,restrained=sorted(map(int,d['fixed'])),
        mass=d['nodal_mass']['story_nearest'].tolist(),gravity=d['gravity'][2::6].tolist(),
        regularized=(d['reg']>0).nonzero()[0].tolist(),
        frames=[[int(i),int(j),a[0],a[1],sec,a[a.index('RELEASE')+1] if 'RELEASE' in a else ''] for i,j,sec,a in d['f']],
        triangles=[[list(map(int,ns)),a[0],a[1],sec] for ns,sec,a in d['ar']])
    (target/'preparation.json').write_text(json.dumps(out,allow_nan=False))
    print('Exported',len(out['coordinates']),len(out['frames']),len(out['triangles']))
    raise SystemExit(0)
sl.splu=capture
analysis.main([str(source),'--output',str(target/'prep'),'--viewer-results','--mesh-size','2','--membrane','T3','--modes','3','--mass-schemes','story_nearest','--backend','superlu'])
