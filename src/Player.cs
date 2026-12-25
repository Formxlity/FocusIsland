using System;
using System.IO;
using System.Threading.Tasks;
using System.Windows.Media.Imaging;
using Windows.Media.Control;
using Windows.Storage.Streams;
namespace FocusIsland {
    sealed class Song {
        public string Title="",Artist="";
        public bool Playing,Available;
        public double Progress;
        public BitmapSource Art;
    }
    sealed class Player {
        GlobalSystemMediaTransportControlsSessionManager manager;
        string last="";
        BitmapSource cover;
        static Task<T> Wait<T>(Windows.Foundation.IAsyncOperation<T> operation) {
            var task=new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
            operation.Completed=(source,status)=>{
                try{task.TrySetResult(source.GetResults());}
                catch(Exception ex){task.TrySetException(ex);}
            };
            return task.Task;
        }
        public async Task<Song> Read(){
            var song=new Song();
            try{
                if(manager==null) manager=await Wait(GlobalSystemMediaTransportControlsSessionManager.RequestAsync());
                var session=manager.GetCurrentSession();
                if(session==null){last="";cover=null;return song;}
                var info=session.GetPlaybackInfo();
                var meta=await Wait(session.TryGetMediaPropertiesAsync());
                song.Playing=info.PlaybackStatus==GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;
                song.Title=meta.Title??"";
                song.Artist=meta.Artist??"";
                song.Available=true;
                var line=session.GetTimelineProperties();
                double length=(line.EndTime-line.StartTime).TotalSeconds;
                if(length>0)song.Progress=Math.Max(0,Math.Min(1,(line.Position-line.StartTime).TotalSeconds/length));
                string key=session.SourceAppUserModelId+"/"+song.Title+"/"+song.Artist;
                if(key!=last){
                    last=key;cover=null;
                    if(meta.Thumbnail!=null)using(var stream=await Wait(meta.Thumbnail.OpenReadAsync())){
                        if(stream.Size>0 && stream.Size<=5*1024*1024)
                        using(var reader=new DataReader(stream)){
                            uint count=await Wait(reader.LoadAsync((uint)stream.Size));
                            var bytes=new byte[count];reader.ReadBytes(bytes);
                            using(var image=new MemoryStream(bytes)){
                                var src=new BitmapImage();src.BeginInit();src.StreamSource=image;
                                src.CacheOption=BitmapCacheOption.OnLoad;src.DecodePixelWidth=146;
                                src.EndInit();src.Freeze();cover=src;
                            }
                        }
                    }
                }
                song.Art=cover;
            }catch{manager=null;}
            return song;
        }
        public async Task<bool> Command(int direction){
            try {
                if(manager==null)return false;
                var s=manager.GetCurrentSession();
                if(s==null)return false;
                return await Wait(direction==0 ? s.TryTogglePlayPauseAsync() :
                    direction<0 ? s.TrySkipPreviousAsync() : s.TrySkipNextAsync());
            }catch{return false;}
        }
    }
}
