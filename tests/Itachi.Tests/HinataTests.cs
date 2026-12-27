using Itachi.Voice;
namespace Itachi.Tests;

public class HinataTests
{
    [Theory]
    [InlineData("Hey, Hinata!", true)]
    [InlineData("Hey Hinaata.", true)]
    [InlineData("Hi Hinata", true)]
    [InlineData("Wake up, Hinata!", true)]
    [InlineData("Wake up Hinata send money", false)]
    [InlineData("Wake up", false)]
    [InlineData("I watched Hinata", false)]
    [InlineData("Hey, open Chrome", false)]
    [InlineData("Hey Hinata send that", false)]
    [InlineData("Hey Mira", false)]
    [InlineData("Hinata", false)]
    public void StrictGreeting(string text, bool expected) => Assert.Equal(expected, Whisper.IsGreeting(text));

    [Theory]
    [InlineData("Search for the gaming videos on YouTube.", "gaming videos")]
    [InlineData("Search for travel tips on YouTube in Google Chrome.", "travel tips")]
    [InlineData("Open YouTube, search for gaming videos.", "gaming videos")]
    [InlineData("Open Chrome. Search YouTube for gaming videos.", "gaming videos")]
    [InlineData("Open Google Chrome and search for funny cats on YouTube.", "funny cats")]
    [InlineData("Do not search YouTube for anything", null)]
    [InlineData("Open Chrome", null)]
    public void SpokenSearch(string words, string? expected)
    {
        var request = Conversation.SpokenSearch(words);
        if (expected == null) Assert.Null(request);
        else Assert.Equal(expected, Itachi.Core.Mind.Router.Read(request!)?["q"]);
    }

    [Theory]
    [InlineData("type hello","hello")]
    [InlineData("type karo hello","hello")]
    [InlineData("hello likh do","hello")]
    [InlineData("टाइप करो नमस्ते","नमस्ते")]
    [InlineData("do not type hello",null)]
    [InlineData("type hello\nworld",null)]
    public void Dictation(string heard,string? expected)
    {
        var words=Conversation.SpokenDictation(heard);
        Assert.Equal(expected,words==null ? null : Itachi.Core.Mind.Router.Read(words)?["text"]);
    }

    [Theory]
    [InlineData("台, hello sunshine.", "en", true)]
    [InlineData("タイ Hello SunShine", "ja", true)]
    [InlineData("Type hello sunshine", "en", false)]
    [InlineData("टाइप करो hello", "hi", false)]
    public void MisdetectedLanguage(string words,string lang,bool retry) =>
        Assert.Equal(retry,Whisper.RetryEnglish(words,lang));

    [Theory]
    [InlineData("Insta kholo","https://www.instagram.com")]
    [InlineData("Chrome mein Instagram open karo","https://www.instagram.com")]
    [InlineData("Open Instagram.com.","https://www.instagram.com")]
    [InlineData("इंस्टा खोलो","https://www.instagram.com")]
    [InlineData("Open Gmail","https://mail.google.com")]
    [InlineData("Open Instagram and send a message",null)]
    [InlineData("Don't open Instagram",null)]
    [InlineData("type instagram.com",null)]
    public void SiteNavigation(string words,string? expected)
    {
        var url=Itachi.Service.Assistant.SiteRequest(words);
        Assert.Equal(expected,url);
        if(url!=null) Assert.Equal("url.open",Itachi.Core.Mind.Router.Read("open "+url)?.Name);
    }

    [Fact] public void RepeatedSpeechNoise()
    {
        Assert.True(Conversation.CorruptSpeech("type hello eeeeeeee"));
        Assert.False(Conversation.CorruptSpeech("type hello sunshine"));
    }

    [Fact] public async Task PhysicalMicWake()
    {
        var report = Environment.GetEnvironmentVariable("HINATA_MIC_CHECK");
        if (string.IsNullOrEmpty(report)) return;
        using var ears = new Ears(false);
        ears.EnableWake(true);
        using var mic = new Mic(() => Environment.GetEnvironmentVariable("HINATA_TEST_MIC"), rawInput: Environment.GetEnvironmentVariable("HINATA_RAW_TEST") == "1");
        int frames = 0, voiced = 0, wakes = 0;
        float peak = 0;
        var clips = new List<float[]>();
        ears.Finished += s => clips.Add(s);
        ears.Woken += () => wakes++;
        mic.Heard += frame =>
        {
            frames++;
            foreach (var sample in frame) peak = Math.Max(peak, Math.Abs(sample));
            ears.Hear(frame);
            if (ears.Hearing) voiced++;
        };
        mic.Start();
        File.WriteAllText(report, "ready");
        await Task.Delay(11000);
        mic.Stop();
        File.WriteAllText(report, $"frames={frames}, peak={peak:F5}, speechFrames={voiced}, wakeHits={wakes}, echo={mic.Echo}");
        Assert.True(frames > 200);
        if (Environment.GetEnvironmentVariable("HINATA_WAKE_BACKUP") == "1")
        {
            using var k = new Itachi.Service.Kernel(Path.Combine(Path.GetTempPath(),"wake-test-"+Guid.NewGuid().ToString("N")), minds:_=>[new Scripted("local")]);
            using var asr = new Whisper(k.Settings);
            int matched = 0;
            foreach (var clip in clips.Where(x => x.Length is >= 8000 and <= 48000))
                if (await asr.CheckGreeting(clip, default)) matched++;
            File.AppendAllText(report, $" clips={clips.Count}, exactGreetings={matched}");
            Assert.True(matched > 0);
        }
    }

    [Fact] public async Task IndianVoicePreview()
    {
        if(Environment.GetEnvironmentVariable("HINATA_PREVIEW") is not { Length: > 0 } path) return;
        using var k = new Itachi.Service.Kernel(Path.Combine(Path.GetTempPath(),"hinata-preview-"+Guid.NewGuid().ToString("N")), minds:_=>[new Scripted("local")]);
        using var voice = new LocalVoice(k.Settings);
        Assert.Equal(32, voice.VoiceFor("hinglish"));
        var samples = new List<float>();
        await foreach (var chunk in voice.Speak("\u0939\u093e\u0901, \u092c\u094b\u0932\u094b! \u092e\u0948\u0902 \u0938\u0941\u0928 \u0930\u0939\u0940 \u0939\u0942\u0901\u0964", "hi", default))
            samples.AddRange(chunk);
        Assert.True(samples.Count > 12000 && samples.Any(x => Math.Abs(x) > .02));
        File.WriteAllBytes(path, Wav.Bytes([..samples], 24000));
    }

    [Fact] public async Task GeminiGreeting()
    {
        var model=Environment.GetEnvironmentVariable("HINATA_LIVE_TEST");
        if(string.IsNullOrEmpty(model)) return;
        using var k=new Itachi.Service.Kernel(Path.Combine(Path.GetTempPath(),"hinata-live-"+Guid.NewGuid().ToString("N")),minds:_=>[new Scripted("local")]);
        var secrets=new Itachi.Service.Secrets(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Hinata","data","secrets"));
        using var live=new LiveSession(secrets,k.Settings,k.Usage,model,new Continuity());
        var audio=new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        live.Audio+=samples=>{if(samples.Length>0)audio.TrySetResult(true);};
        await live.Connect(Itachi.Service.HinataPersona.Delivery + " You are Hinata. Answer a greeting in Hindi.",[],default);
        await live.Tell("Hey Hinata");
        Assert.True(await audio.Task.WaitAsync(TimeSpan.FromSeconds(30)));
    }

    [Fact] public async Task OfflineModels()
    {
        if(Environment.GetEnvironmentVariable("HINATA_OFFLINE_TEST")!="1") return;
        using var k=new Itachi.Service.Kernel(Path.Combine(Path.GetTempPath(),"hinata-models-"+Guid.NewGuid().ToString("N")));
        using var tts=new LocalVoice(k.Settings);
        int size=0;
        await foreach(var part in tts.Speak("हाँ, बोलो!", "hi",default)) size+=part.Length;
        Assert.True(size>0);
        using var timeout=new CancellationTokenSource(TimeSpan.FromSeconds(90));
        var result=await k.Local.Chat(new System.Text.Json.Nodes.JsonArray(new System.Text.Json.Nodes.JsonObject{["role"]="user",["content"]="Say hello."}),null,false,64,null,timeout.Token);
        Assert.True(result.GetProperty("choices").GetArrayLength()>0);
    }

    [Fact] public async Task OfflineGreeting()
    {
        if(Environment.GetEnvironmentVariable("HINATA_OFFLINE_TEST")!="1") return;
        using var kernel=new Itachi.Service.Kernel(Path.Combine(Path.GetTempPath(),"hinata-wake-"+Guid.NewGuid().ToString("N")),minds:_=>[new Scripted("local")]);
        var mic=new FakeMic(); var speaker=new FakeSpeaker();
        using var voice=new Conversation(kernel,mic,speaker);
        kernel.Voice=voice;
        kernel.Settings.Set("voice.wake","true",Itachi.Core.Origin.Owner);
        voice.Arm();
        Assert.True(mic.Running);
        var samples=new List<float>(new float[8000]);
        await foreach(var audio in new WindowsVoice().Speak("Hey Hinata","en",default))
            samples.AddRange(Wav.Resample(audio,24000,16000));
        samples.AddRange(new float[32000]);
        for(int i=0;i+512<=samples.Count;i+=512)
        {
            mic.Feed(samples.GetRange(i,512).ToArray());
            await Task.Delay(32);
        }
        for(int i=0;i<300 && speaker.Samples==0;i++) await Task.Delay(100);
        Assert.True(speaker.Samples>0,System.Text.Json.JsonSerializer.Serialize(voice.Status()));
        for(int i=0;i<80 && voice.State==Talk.Speaking;i++) { speaker.Finish(); await Task.Delay(100); }
        Assert.Equal(Talk.Listening,voice.State);
    }

    [Fact] public void WakePrefix()
    {
        Assert.Equal("open notepad",Itachi.Core.Mind.Router.Strip("Hey Hinata, open notepad"));
        Assert.True(Conversation.Called("Hey Hinata"));
        Assert.False(Conversation.Called("Hey Mira"));
    }

    // Optional integration check with local speech models and Windows TTS.
    [Fact] public async Task WakeAudio()
    {
        if (Environment.GetEnvironmentVariable("HINATA_AUDIO_TEST")!="1") return;
        foreach(var (words,expected) in new[] { ("Hey Hinata",true), ("Hey Hinata, open notepad",true), ("Good morning everyone",false), ("Hey Mira",false) })
        {
            using var ear=new Ears(false);
            ear.EnableWake(true);
            int hits=0;
            ear.Woken+=()=>hits++;
            List<float> audio = new(new float[8000]);
            await foreach(var samples in new WindowsVoice().Speak(words,"en",default))
                audio.AddRange(Wav.Resample(samples,24000,16000));
            audio.AddRange(new float[32000]);
            for(int i=0;i+512<=audio.Count;i+=512) ear.Hear(audio.GetRange(i,512).ToArray());
            Assert.True(hits==(expected ? 1 : 0),words+" hits="+hits);
        }
    }
}
