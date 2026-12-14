"""Rebuild the local RU/EN classifier with Python 3 and NumPy."""
import os
os.environ["OPENBLAS_NUM_THREADS"]="1"
from pathlib import Path
import numpy as np
rng=np.random.default_rng(20261213)
en="qwertyuiop[]asdfghjkl;'zxcvbnm,.`"
ru="йцукенгшщзхъфывапролджэячсмитьбюё"
K=len(en)+1
data={}
for label,abc in enumerate((en,ru)):
    for line in Path(("en","ru")[label]+".txt").read_text(encoding="utf8").splitlines():
        word,count=line.split()
        if 3<=len(word)<=24 and word.isalpha() and all(c in abc for c in word):
            data.setdefault(tuple(abc.index(c)+1 for c in word),set()).add(label)
rows=[(w,next(iter(v))) for w,v in data.items() if len(v)==1]
rng.shuffle(rows)
test,train=rows[:8000],rows[8000:]
def features(rows):
    x=np.zeros((len(rows),K*K),np.float32)
    y=np.zeros(len(rows),np.float32)
    for i,(w,y[i]) in enumerate(rows):
        prev=0
        for c in w:
            x[i,prev*K+c]+=1
            prev=c
        x[i]/=len(w)**0.5
    return x,y
x,y=features(train)
# Two smoothed character trigram models with bigram backoff.
counts=np.zeros((2,K,K,K))
for w,label in train:
    a=b=0
    for c in w:
        counts[label,a,b,c]+=1
        a,b=b,c
big=counts.sum(axis=1)+.2
big/=big.sum(axis=-1,keepdims=True)
p=(counts+6*big[:,None,:,:])/(counts.sum(axis=-1,keepdims=True)+6)
odds=np.log(p[1]/p[0])
W=rng.normal(0,.08,(K*K,16)).astype('f')
b=np.zeros(16,'f')
v=rng.normal(0,.1,16).astype('f')
params=[W,b,v]
m=[np.zeros_like(t) for t in params]
r=[np.zeros_like(t) for t in params]
for epoch in range(6):
    for ids in np.array_split(rng.permutation(len(y)),160):
        z=x[ids]
        h=np.tanh(z@W+b)
        err=(1/(1+np.exp(-(h@v)))-y[ids])/len(ids)
        dh=err[:,None]*v*(1-h*h)
        for t,g,a,s in zip(params,[z.T@dh,dh.sum(0),h.T@err],m,r):
            a[:]=.9*a+.1*g
            s[:]=.999*s+.001*g*g
            t-=.008*a/(np.sqrt(s)+1e-7)
with open("hybrid.bin","wb") as f:
    for t in [W,b,v,odds]: t.astype("<f4").tofile(f)
X,Y=features(test)
logit=np.tanh(X@W+b)@v
ng=np.array([sum(odds[a,b,c] for a,b,c in zip((0,0)+w,(0,)+w,w)) for w,_ in test])
scores=.60*logit+.40*ng
strong=np.abs(scores)>=7
for name,out in [("network",logit),("trigram",ng),("blend",scores)]:
    print(name,int(((out>0)==Y).sum()),"/",len(Y))
print("training",len(train),"strong",strong.sum(),"errors",(((scores>0)!=Y)&strong).sum())
