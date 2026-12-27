"""Read the data-only subset of NRBF used by the supplied 4.9.18 settings.
No .NET types are activated. Unsupported records stop the reader.
"""
import io
import re
import struct

HEADER = bytes.fromhex("0001000000ffffffff0100000000000000")

def blocks(data):
    offsets = [m.start() for m in re.finditer(re.escape(HEADER),data)] + [len(data)]
    for start,end in zip(offsets,offsets[1:]):
        if data[start+103] != 5:
            continue
        name=data[start+109:start+109+data[start+108]].decode('utf-8').split('.')[-1]
        yield name,start,data[start:end]

class Table:
    def __init__(self, data):
        self.stream=io.BytesIO(data)
        self.refs={}
        self.meta={}
        self.limit=len(data)
        if self.read(17)!=HEADER:
            raise ValueError("Unexpected table header")
        while self.stream.tell()<len(data):
            kind=self.byte()
            if kind==11: break
            self.record(kind)
        if self.stream.tell()!=len(data):
            raise ValueError("Incomplete table")

    def read(self,n):
        if n<0 or n>self.limit: raise ValueError("Invalid length")
        data=self.stream.read(n)
        if len(data)!=n: raise EOFError("Truncated data")
        return data

    def byte(self):return self.read(1)[0]
    def i(self):return struct.unpack('<i',self.read(4))[0]

    def string(self):
        size=0
        for shift in range(0,35,7):
            b=self.byte()
            size|=(b&127)<<shift
            if b<128:return self.read(size).decode('utf8')
        raise ValueError("Invalid string length")

    def primitive(self,t):
        if t==18:return self.string()
        fmt={1:'?',2:'B',6:'d',7:'h',8:'i',9:'q',10:'b',11:'f',12:'q',13:'Q',14:'H',15:'I',16:'Q'}[t]
        return struct.unpack('<'+fmt,self.read(struct.calcsize(fmt)))[0]

    def details(self,t):
        if t in (0,7):return self.byte()
        if t==3:return self.string()
        if t==4:return (self.string(),self.i())
        if t not in (1,2,5,6):raise ValueError("Unsupported type")
        return None

    def record(self,k):
        if k==12:return self.i(),self.string()
        if k==10:return None
        if k==9:return (self.i(),)
        if k==8:return self.primitive(self.byte())
        if k not in (1,4,5,6,7,15,16,17):raise ValueError((k,self.stream.tell()))
        oid=self.i()
        if k==6:
            value=self.string()
        elif k in (1,4,5):
            if k==1:
                fields=self.meta[self.i()]
            else:
                self.string()
                count=self.i()
                if not 0<=count<4096:raise ValueError("Invalid column count")
                names=[self.string() for _ in range(count)]
                fields=[(name,t,self.details(t)) for name,t in zip(names,self.read(count))]
                if k==5:self.i()
                self.meta[oid]=fields
            value={key:self.primitive(arg) if t==0 else self.record(self.byte()) for key,t,arg in fields}
        else:
            if k==7:
                if self.byte()!=0 or self.i()!=1:raise ValueError("Unsupported array shape")
                count=self.i()
                t=self.byte()
                arg=self.details(t)
            else:
                count=self.i()
                t=0 if k==15 else 1
                arg=self.byte() if k==15 else None
            if not 0<=count<=self.limit:raise ValueError("Invalid array count")
            if t==0:
                value=[self.primitive(arg) for _ in range(count)]
            else:
                value=[]
                while len(value)<count:
                    kind=self.byte()
                    if kind in (13,14):
                        n=self.byte() if kind==13 else self.i()
                        if n<=0 or n>count-len(value):raise ValueError("Invalid null run")
                        value.extend([None]*n)
                    else:value.append(self.record(kind))
        self.refs[oid]=value
        return value

    def resolve(self,x):
        if isinstance(x,tuple):return self.resolve(self.refs[x[0]])
        if isinstance(x,list):return [self.resolve(y) for y in x]
        if isinstance(x,dict):
            if '_items' in x and '_size' in x:
                return self.resolve(x['_items'])[:x['_size']]
            return {key:self.resolve(v) for key,v in x.items()}
        return x

    def rows(self):
        return next(iter(self.resolve(self.refs[1]).values()))
