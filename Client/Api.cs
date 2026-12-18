using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json.Nodes;

namespace Market;
class Api
{
    readonly HttpClient http=new(){BaseAddress=new Uri("http://localhost:5184/"),Timeout=TimeSpan.FromSeconds(15)};
    public void Token(string? token)=>http.DefaultRequestHeaders.Authorization=
        token==null?null:new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer",token);
    public async Task<JsonNode> Send(string url,object? data=null,string method="GET"){
        using var req=new HttpRequestMessage(new HttpMethod(method),url);
        if(data!=null)req.Content=JsonContent.Create(data);
        using var response=await http.SendAsync(req);
        string raw=await response.Content.ReadAsStringAsync();
        if(!response.IsSuccessStatusCode){
            string? message=null;
            try{message=JsonNode.Parse(raw)?["error"]?.ToString();}catch(System.Text.Json.JsonException){}
            throw new Exception(message??"Ошибка HTTP "+(int)response.StatusCode);
        }
        return JsonNode.Parse(raw)!;
    }
    public async Task<JsonNode[]> List(string url)=>(await Send(url)).AsArray().Select(x=>x!).ToArray();
}
