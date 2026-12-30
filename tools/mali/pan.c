#include <EGL/egl.h>
#include <EGL/eglext.h>
#include <GLES3/gl32.h>
#include <gbm.h>
#include <fcntl.h>
#include <stdio.h>
#include <stdlib.h>
#include <string.h>
#include <unistd.h>
static char*rd(const char*f){FILE*h=fopen(f,"rb");if(!h)return 0;fseek(h,0,2);long n=ftell(h);rewind(h);char*b=malloc(n+1);fread(b,1,n,h);b[n]=0;fclose(h);return b;}
int main(int c,char**v){int fd=open("/dev/dri/renderD128",O_RDWR);if(fd<0){perror("open");return 1;}struct gbm_device*g=gbm_create_device(fd);
EGLDisplay d=eglGetPlatformDisplay(EGL_PLATFORM_GBM_KHR,g,0);EGLint a,b;if(!eglInitialize(d,&a,&b)){printf("init %x\n",eglGetError());return 1;}eglBindAPI(EGL_OPENGL_ES_API);
EGLint at[]={EGL_CONTEXT_MAJOR_VERSION,3,EGL_CONTEXT_MINOR_VERSION,1,EGL_NONE};EGLContext x=eglCreateContext(d,EGL_NO_CONFIG_KHR,0,at);if(!x){printf("ctx %x\n",eglGetError());return 1;}eglMakeCurrent(d,0,0,x);
fprintf(stderr,"%s | %s\n",glGetString(GL_RENDERER),glGetString(GL_VERSION));
for(int i=1;i<c;i++){char p[512];GLuint pr=glCreateProgram();for(int s=0;s<2;s++){snprintf(p,512,"%s.%s.glsl",v[i],s?"frag":"vert");const char*t=rd(p);GLuint sh=glCreateShader(s?GL_FRAGMENT_SHADER:GL_VERTEX_SHADER);glShaderSource(sh,1,&t,0);glCompileShader(sh);GLint ok;glGetShaderiv(sh,GL_COMPILE_STATUS,&ok);if(!ok){char l[2000];glGetShaderInfoLog(sh,2000,0,l);printf("%s: %s\n",p,l);}glAttachShader(pr,sh);}
fprintf(stderr,"## %s\n",v[i]);glLinkProgram(pr);GLint ok;glGetProgramiv(pr,GL_LINK_STATUS,&ok);if(!ok){char l[2000];glGetProgramInfoLog(pr,2000,0,l);printf("%s link: %s\n",v[i],l);}glFinish();}
return 0;}
