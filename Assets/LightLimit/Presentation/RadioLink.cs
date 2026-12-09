using System;
using System.Collections;
using System.Net;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

namespace LightLimit
{
    [Serializable] public sealed class Transmission { public int id,author; public string name,body; }
    [Serializable] public sealed class RadioState
    {
        public int pilot,units,members,wait;
        public string token,name,region,channel,clan,error;
        public string[] clans;
        public Transmission[] messages;
    }
    [Serializable] public sealed class RadioCommand
    {
        public string op,name,region,channel,text,nonce;
        public int target;
    }
    public sealed class RadioLink : MonoBehaviour
    {
        public RadioState State {get; private set;}
        public string Address {get; private set;}
        public string Channel {get; private set;}="world";
        public string Notice {get; private set;}="";
        public bool Busy {get; private set;}
        public int Remaining => State==null?0:Mathf.Max(0,State.wait-Mathf.FloorToInt(Time.unscaledTime-received));
        public event Action<string> Changed;
        float received,nextPoll;
        bool queued;
        string token;
        void Awake(){Address=PlayerPrefs.GetString("radio.address","http://127.0.0.1:8778");}
        string Key => "radio.token."+Hash128.Compute(Address);
        static bool LocalAddress(Uri uri)
        {
            if(uri.IsLoopback)return true;
            if(!IPAddress.TryParse(uri.Host,out var ip))return false;
            var bytes=ip.GetAddressBytes();
            return bytes.Length==4 && (bytes[0]==10 || bytes[0]==192 && bytes[1]==168 ||
                bytes[0]==172 && bytes[1]>=16 && bytes[1]<=31);
        }
        public void Connect(string address,string nickname,string region)
        {
            if(Busy)return;
            if(!Uri.TryCreate(address.Trim(),UriKind.Absolute,out var uri) || uri.UserInfo!="" ||
                uri.Query!="" || uri.Fragment!="" || !(uri.Scheme=="https" || uri.Scheme=="http" && LocalAddress(uri)))
            {Notice="Для сервера в интернете нужен адрес https://. В локальной сети подойдёт http:// и IP компьютера.";return;}
            Address=uri.AbsoluteUri.TrimEnd('/');token=PlayerPrefs.GetString(Key,"");Channel="world";
            StartCoroutine(Send(new RadioCommand{op=string.IsNullOrEmpty(token)?"register":"sync",name=nickname.Trim(),region=region,channel=Channel},true));
        }
        public void Disconnect()
        {
            if(Busy||queued)return;
            State=null;token=null;Notice="";Channel="world";Changed?.Invoke("disconnect");
        }
        public void SelectChannel(string channel)
        {
            if(State!=null && !Busy){Channel=channel;StartCoroutine(Send(new RadioCommand{op="sync",channel=channel},false));}
        }
        public void Poll()
        {
            if(State!=null && !Busy && !queued && Time.unscaledTime>=nextPoll)
                StartCoroutine(Send(new RadioCommand{op="sync",channel=Channel},false));
        }
        public void Act(string op,string value="",int target=0)
        {
            if(State==null||queued)return;
            StartCoroutine(Enqueue(new RadioCommand{op=op,channel=Channel,text=value,target=target,nonce=Guid.NewGuid().ToString("N")}));
        }
        IEnumerator Enqueue(RadioCommand cmd)
        {
            queued=true;
            while(Busy)yield return null;
            yield return Send(cmd,false);queued=false;
        }
        IEnumerator Send(RadioCommand cmd,bool opening)
        {
            Busy=true;
            if(opening)Notice="Настраиваем связь…";
            using(var req=new UnityWebRequest(Address+"/v1/radio","POST"))
            {
                req.timeout=7;req.redirectLimit=0;
                req.uploadHandler=new UploadHandlerRaw(Encoding.UTF8.GetBytes(JsonUtility.ToJson(cmd)));
                req.downloadHandler=new DownloadHandlerBuffer();req.SetRequestHeader("Content-Type","application/json");
                if(!string.IsNullOrEmpty(token))req.SetRequestHeader("Authorization","Bearer "+token);
                yield return req.SendWebRequest();
                RadioState reply=null;
                try{reply=JsonUtility.FromJson<RadioState>(req.downloadHandler.text);}catch(ArgumentException){}
                Busy=false;nextPoll=Time.unscaledTime+4;
                if(req.result!=UnityWebRequest.Result.Success || reply==null || reply.pilot<=0)
                {
                    Notice=string.IsNullOrEmpty(reply?.error)?"Сервер не ответил. Проверьте адрес и подключение.":reply.error;
                    if(cmd.op=="sync" && State!=null)Channel=State.channel;
                    if(req.responseCode==401){PlayerPrefs.DeleteKey(Key);PlayerPrefs.Save();token=null;State=null;Changed?.Invoke("disconnect");}
                    if(req.responseCode==403){State=null;Changed?.Invoke("disconnect");}
                    nextPoll=Time.unscaledTime+12;yield break;
                }
                if(opening)
                {
                    if(!string.IsNullOrEmpty(reply.token)){token=reply.token;PlayerPrefs.SetString(Key,token);reply.token="";}
                    PlayerPrefs.SetString("radio.address",Address);PlayerPrefs.Save();
                }
                State=reply;Channel=reply.channel;received=Time.unscaledTime;
                if(cmd.op!="sync"||opening||Notice.StartsWith("Сервер"))Notice=cmd.op=="report"?"Жалоба отправлена модератору.":"";
                Changed?.Invoke(opening?"connect":cmd.op);
            }
        }
    }
}
