// Adapted from buraakoztoprak/socksproject native/NeviSocks/ProxyTelemetry.cs (2.0.21) at user request.
using System;
using System.Globalization;
sealed class TrafficRates {
    long ticks,sent,received;public double Upload,Download;
    public void Update(long timestamp,long outgoing,long incoming) {
        double elapsed=(timestamp-ticks)/(double)TimeSpan.TicksPerSecond;
        if(ticks!=0&&elapsed>=0&&elapsed<0.9)return; // Counters are sampled about once a second.
        if(ticks==0||elapsed<0||elapsed>10||outgoing<sent||incoming<received)Upload=Download=0;
        else{Upload=(outgoing-sent)/elapsed;Download=(incoming-received)/elapsed;}
        ticks=timestamp;sent=outgoing;received=incoming;
    }
    public static string Text(double value) {
        var culture=CultureInfo.GetCultureInfo("tr-TR");
        return value>=1048576?(value/1048576).ToString("0.0",culture)+" MB/s":value>=1024?(value/1024).ToString("0.0",culture)+" KB/s":value.ToString("0",culture)+" B/s";
    }
    // Based on the TCP connect time to the proxy and on recent proxy failures; not the in-game ping.
    public static string Quality(long? milliseconds,bool failing) {
        if(!milliseconds.HasValue)return "Yanıt yok";if(failing)return "Sorunlu";
        return milliseconds<=80?"Çok iyi":milliseconds<=180?"İyi":milliseconds<=350?"Orta":"Zayıf";
    }
}
