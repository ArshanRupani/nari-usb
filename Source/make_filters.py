from pathlib import Path
import numpy as np,hashlib,zipfile,wave,io
p=Path(__file__).resolve().parent
b=(p/'diffuse.zip').read_bytes()
if hashlib.sha256(b).hexdigest()!='a48e73137390626ef1e45d1de6a4d98530c6aa570e71b40f7c4442241ed5fa22': raise ValueError("Unexpected MIT archive")
z=zipfile.ZipFile(io.BytesIO(b))
def response(a):
 name='elev0/H0e%03da.wav'%a
 with wave.open(io.BytesIO(z.read(name))) as w:
  assert (w.getframerate(),w.getnchannels(),w.getsampwidth())==(44100,2,2)
  data=np.frombuffer(w.readframes(w.getnframes()),dtype='<i2').reshape(-1,2).astype('float64')/32768.
 dt=np.arange(144)[:,None]*44100/48000-np.arange(data.shape[0])[None,:]
 y=((np.sinc(dt)*np.sinc(dt/16)*(np.abs(dt)<16))@data)*44100/48000
 if a%30==0:print(a, data.shape,abs(y).argmax(axis=0),np.round(np.linalg.norm(y,axis=0),3),y.sum(axis=0).round(2))
 return y.T
h=np.stack([response(a) for a in range(0,181,5)])
h/=np.sqrt(np.mean(np.sum(h**2,axis=2)))
(p/'Kemar48.bin').write_bytes(h.astype('<f4').tobytes())
print(h.shape)
