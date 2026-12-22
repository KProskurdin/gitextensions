using System; using System.Drawing; using System.Drawing.Imaging; using System.Runtime.InteropServices;
public static class PairCmp {
 static float[] Small(Bitmap b, int f, out int w, out int h) { w=b.Width/f; h=b.Height/f; var r=new float[w*h*3]; var d=b.LockBits(new Rectangle(0,0,b.Width,b.Height),ImageLockMode.ReadOnly,PixelFormat.Format32bppArgb);
  try { var row=new byte[d.Stride]; for(int y=0;y<h*f;y++){ Marshal.Copy(d.Scan0+y*d.Stride,row,0,row.Length); int o=(y/f)*w*3; for(int x=0;x<w*f;x++){ int p=o+(x/f)*3,q=x*4; r[p]+=row[q]; r[p+1]+=row[q+1]; r[p+2]+=row[q+2]; } } } finally { b.UnlockBits(d); }
  float k=1f/(f*f); for(int i=0;i<r.Length;i++) r[i]*=k; return r; }
 // share of 6x6 pixel blocks whose average color differs, compared from the top left corner over the common area
 public static string Do(string a, string b, int f, int limit) { using var x=new Bitmap(a); using var y=new Bitmap(b); int w1,h1,w2,h2; var p=Small(x,f,out w1,out h1); var q=Small(y,f,out w2,out h2); int w=Math.Min(w1,w2),h=Math.Min(h1,h2); int n=0;
  for(int j=0;j<h;j++) for(int i=0;i<w;i++){ int s=(j*w1+i)*3,t=(j*w2+i)*3; if(Math.Abs(p[s]-q[t])>limit||Math.Abs(p[s+1]-q[t+1])>limit||Math.Abs(p[s+2]-q[t+2])>limit) n++; }
  return x.Width+"|"+x.Height+"|"+y.Width+"|"+y.Height+"|"+(w*h==0?0:100.0*n/(w*h)).ToString("0.0",System.Globalization.CultureInfo.InvariantCulture); } }
