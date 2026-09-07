using System.Net.Http;
using System.Text;
using System.Threading.Tasks;
using UnityEngine;
public static class DiscordNotifier
{
    private static readonly HttpClient client = new HttpClient();
    private const string webhookUrl = "https://discord.com/api/webhooks/1397885056894111744/ZfKEgVFRKRRAwBGzbB1cgesYZAHHQnXprNi-2AkJ--QjhyIzedNnLwx_OwMlDTjt6apg";

    public static async void SendDiscordMessage(string message)
    {
        var json = "{\"content\": \"" + message + "\"}";
        var content = new StringContent(json, Encoding.UTF8, "application/json");
        await client.PostAsync(webhookUrl, content);
    }

    public static void OnTaskComplete(string database)
    {
        SendDiscordMessage("Completed: "+ database);
    }
}
