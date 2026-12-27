"""Check use records, simulation owners and building groups for each shipped region."""
import struct
from collections import Counter
import numpy as np
from regions import out,regions
from uses import choose,HOTEL,FOOD,HOSPITAL,SCHOOL,FLAT,MIXED,OFFICE,POPULATION

def check(key):
    data=(out/f'{key}.city').read_bytes()
    n=512*512
    _,kind,level,design,people=np.frombuffer(data,'u1',n*5,36+2048**2).reshape(5,n)
    p=36+2048**2+17*n
    def read(fmt):
        nonlocal p
        reader=struct.Struct('<'+fmt)
        fields=reader.unpack_from(data,p);p+=reader.size
        return fields
    for _ in range(read('I')[0]):p+=5+data[p+4]
    anchors=[]
    for _ in range(read('I')[0]):
        typ,k,seed,h,base,w,nv,nr,nt=read('Bii3fHHi')
        if typ==1:anchors.append(k)
        p+=8*nv+2*(nr+nt)
    tag,count=read('4sI')
    assert tag==b'BLD1'
    groups=[]
    for _ in range(count):
        size,=read('I')
        groups.append(np.frombuffer(data,'<u4',size,p));p+=4*size
    tag,count=read('4sI')
    assert tag==b'USE1' and count==len(anchors) and len(data)==p+6*count
    uses=np.frombuffer(data,'u1',offset=p).reshape(-1,6)
    for group in groups:
        assert np.all(uses[group,:4]==uses[group[0],:4])
    assert np.all((uses[:,2]>=1)&(uses[:,2]<=4))
    assert np.all(np.isin(uses[:,0],[2,3,4,8,9]))
    assert np.all((uses[:,1]>=1)&(uses[:,1]<=3))
    owners=np.asarray(anchors)
    order=np.lexsort((np.arange(count),-uses[:,4].astype(int),owners))
    chosen=order[np.r_[True,np.diff(owners[order])!=0]]
    assert np.array_equal(uses[chosen,0],kind[owners[chosen]])
    assert np.array_equal(uses[chosen,1],design[owners[chosen]])
    assert np.array_equal(uses[chosen,5],level[owners[chosen]])
    assert not np.any(people[kind!=2])
    assert np.all(people<=np.where(design==1,4,16+level*10))
    assert people.sum()==POPULATION[key]
    print(regions[key][0],count,'parts,',len(chosen),'lots,',int(people.sum()),'residents')

if __name__=='__main__':
    assert choose(5,HOSPITAL,Counter([FOOD]),12,100)[0]==HOSPITAL
    assert choose(9,SCHOOL,Counter([FOOD]),16,550)[0]==SCHOOL
    assert choose(7,None,Counter([HOTEL]),48,900)[0]==HOTEL
    assert choose(5,FLAT,Counter([FOOD]),17,150)[0]==MIXED
    assert choose(6,None,Counter([OFFICE]),33,150)[0]==OFFICE
    assert choose(8,None,Counter(),9,130)[1]==1
    for key in regions:check(key)
