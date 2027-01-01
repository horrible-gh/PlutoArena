// Drives the UNMODIFIED pluto-scr-tuned.dll (loaded as is) with a synthetic
// command stream and counts what reaches StarCraft's send_command().
#include <windows.h>
#include <stdio.h>
#include <stdlib.h>
#include <math.h>
#define RVA_CTOR  0x20fa0
#define RVA_RESET 0x22920
#define RVA_BEGIN 0x21a80
#define RVA_DRAIN 0x21d20
// 20 MB behind the exe header stand in for StarCraft's image.
static unsigned char game[0x1400000] __attribute__((aligned(4096)));
static long orders,sels; static int minute_cnt[64], cur;
static void __cdecl fake_send(const unsigned char*p,size_t n){ if(p[0]==0x63)sels++; else orders++; minute_cnt[cur/1429]++; }
static unsigned long long rs; static double rnd(void){ rs^=rs<<13; rs^=rs>>7; rs^=rs<<17; return (rs>>11)/9007199254740992.0; }
static int pois(double l){ double L=exp(-l),p=1;int k=0; do{k++;p*=rnd();}while(p>L); return k-1; }
// demand profile: opening ramps up, then macro with fights (bursts)
static double profile(int f){ double m=f/1428.6; double base= m<1?0.25: m<3?0.55:0.9; int s=(f/24)%60; if(m>3 && s<15) base=2.0; return base; }
int main(int c,char**v){
  // dll, demand (orders/min unlimited), selection ratio, frames, seed, verbose
  double dem=atof(v[2]),sel=atof(v[3]); int frames=atoi(v[4]); rs=88172645463325252ULL^(atoi(v[5])*2654435761ULL);
  unsigned char*img=(unsigned char*)GetModuleHandleA(0); DWORD o;
  unsigned char*snd=img+0x33a250,*mp=img+(0x123f7bc-0x4a0000);
  if(snd<game||mp>=game+sizeof game){printf("layout\n");return 2;}
  VirtualProtect(snd,16,PAGE_EXECUTE_READWRITE,&o); snd[0]=0xe9; *(int*)(snd+1)=(int)((unsigned char*)fake_send-(snd+5)); *mp=1;
  HMODULE d=LoadLibraryA(v[1]); if(!d){printf("load %lu\n",GetLastError());return 3;}
  unsigned char*b=(unsigned char*)d;
  void*obj=calloc(1,0x12600);
  ((void*(__thiscall*)(void*))(b+RVA_CTOR))(obj);
  ((void(__thiscall*)(void*))(b+RVA_RESET))(obj);  // as at every game start
  void*ucrt=LoadLibraryA("ucrtbase.dll"); void*(*fo)(const char*,const char*)=(void*)GetProcAddress(ucrt,"fopen");
  void*log=fo("h_bridge.log","w"); int(*fl)(void*)=(void*)GetProcAddress(ucrt,"fclose");
  unsigned char*mem=*(unsigned char**)obj; unsigned char*q=mem+0x654880-0x512000; unsigned*ql=(unsigned*)(mem+0x654aa0-0x512000);
  long want_o=0,want_s=0; double norm=0; for(int f=1;f<frames;f++)norm+=profile(f); norm/=frames;
  for(int f=1;f<frames;f++){ cur=f;
    ((void(__thiscall*)(void*,void*,int))(b+RVA_BEGIN))(obj,log,f);
    if(f%6==0){ int n=pois(dem/1428.6*6*profile(f)/norm); unsigned l=0;
      for(int i=0;i<n&&i<30;i++){ if(rnd()<sel){ q[l++]=9;q[l++]=0; want_s++; }
        memset(q+l,0,10); q[l]=0x14; l+=10; want_o++; } *ql=l; }
    ((unsigned(__thiscall*)(void*,void*,int))(b+RVA_DRAIN))(obj,log,f);
  }
  double min=frames/1428.6; fl(log);
  printf("delay_frames=%d reaction=%d apm=%g max=%g stale=%u | demand %.1f+%.1f | sent orders %.1f sel %.1f total %.1f\n",
   *(int*)((char*)obj+0x124a0),*(int*)((char*)obj+0x124a4),*(double*)((char*)obj+0x124a8),*(double*)((char*)obj+0x124b8),*(unsigned*)((char*)obj+0x124c4),
   want_o/min,want_s/min,orders/min,sels/min,(orders+sels)/min);
  fflush(stdout); TerminateProcess(GetCurrentProcess(),0); }
