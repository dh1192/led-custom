#include <windows.h>
#include <mmdeviceapi.h>
#include <audioclient.h>
#include <ksmedia.h>
#include <new>
#include <cmath>
#include <cstring>

// All calls for a session run on its owning capture thread.
struct Loopback {
    IMMDeviceEnumerator* endpoints{};
    IMMDevice* device{};
    IAudioClient* client{};
    IAudioCaptureClient* capture{};
    WAVEFORMATEX* format{};
    bool floating{}, started{}, apartment{};
    ~Loopback() {
        if(started) client->Stop();
        if(capture) capture->Release();
        if(client) client->Release();
        if(device) device->Release();
        if(endpoints) endpoints->Release();
        CoTaskMemFree(format);
        if(apartment) CoUninitialize();
    }
    bool open(){
        HRESULT hr=CoInitializeEx(nullptr,COINIT_MULTITHREADED);
        apartment=SUCCEEDED(hr);
        if(FAILED(hr) && hr!=RPC_E_CHANGED_MODE)return false;
        if(FAILED(CoCreateInstance(__uuidof(MMDeviceEnumerator),nullptr,CLSCTX_ALL,IID_PPV_ARGS(&endpoints)))
           || FAILED(endpoints->GetDefaultAudioEndpoint(eRender,eMultimedia,&device))
           || FAILED(device->Activate(__uuidof(IAudioClient),CLSCTX_ALL,nullptr,(void**)&client))
           || FAILED(client->GetMixFormat(&format)))return false;
        int tag=format->wFormatTag,bits=format->wBitsPerSample;
        if(tag==WAVE_FORMAT_EXTENSIBLE && format->cbSize>=22)tag=((WAVEFORMATEXTENSIBLE*)format)->SubFormat.Data1;
        floating=tag==WAVE_FORMAT_IEEE_FLOAT;
        if(!(floating && bits==32) && !(tag==WAVE_FORMAT_PCM && (bits==16 || bits==24 || bits==32)))return false;
        if(!format->nChannels || FAILED(client->Initialize(AUDCLNT_SHAREMODE_SHARED,AUDCLNT_STREAMFLAGS_LOOPBACK,2000000,0,format,nullptr))
           || FAILED(client->GetService(IID_PPV_ARGS(&capture))) || FAILED(client->Start()))return false;
        return started=true;
    }
    float sample(const BYTE* p) const {
        if(floating){float f;memcpy(&f,p,4);return f;}
        if(format->wBitsPerSample==16){short s;memcpy(&s,p,2);return s/32768.f;}
        if(format->wBitsPerSample==24){int s=(p[2]<<16)|(p[1]<<8)|p[0];if(s&0x800000)s-=0x1000000;return s/8388608.f;}
        int s;memcpy(&s,p,4);return s/2147483648.f;
    }
};
extern "C" void* open_loopback(){void* mem=HeapAlloc(GetProcessHeap(),0,sizeof(Loopback));if(!mem)return nullptr;auto c=new(mem) Loopback();if(c->open())return c;c->~Loopback();HeapFree(GetProcessHeap(),0,c);return nullptr;}
extern "C" void close_loopback(void* ctx){if(ctx){static_cast<Loopback*>(ctx)->~Loopback();HeapFree(GetProcessHeap(),0,ctx);}}
extern "C" int read_loopback(void* ctx,float* out,int count){
    auto c=static_cast<Loopback*>(ctx);if(!c || !out || count<=0)return -1;
    UINT32 size=0;int written=0;
    for(int batch=0;batch<32;batch++){
        if(FAILED(c->capture->GetNextPacketSize(&size)))return -1;
        if(!size)break;
        BYTE* data;DWORD flags;UINT32 frames;
        if(FAILED(c->capture->GetBuffer(&data,&frames,&flags,nullptr,nullptr)))return -1;
        for(UINT32 i=0;i<frames;i++){
            float mono=0;
            if(!(flags&AUDCLNT_BUFFERFLAGS_SILENT)){
                const BYTE* frame=data+i*c->format->nBlockAlign;
                for(int j=0;j<c->format->nChannels;j++)mono+=c->sample(frame+j*c->format->wBitsPerSample/8);
                mono/=c->format->nChannels;
            }
            out[written++%count]=mono;
        }
        c->capture->ReleaseBuffer(frames);
    }
    if(written>count){int shift=written%count;float tmp[512];if(count!=512)return -1;for(int i=0;i<count;i++)tmp[i]=out[(shift+i)%count];memcpy(out,tmp,sizeof(tmp));}
    return written<count?written:count;
}

