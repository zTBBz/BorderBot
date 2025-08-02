using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Xml;
using System.Xml.Serialization;
using System.Net;
using System.Diagnostics;
using DSharpPlus;
using DSharpPlus.Net;
using DSharpPlus.Entities;
using DSharpPlus.EventArgs;
using System.Threading;
using System.Security.Cryptography.X509Certificates;
using System.Threading.Channels;
using System.Drawing;
using DSharpPlus.CommandsNext.Converters;
using Microsoft.VisualBasic;
using System.Net.Mail;
using System.Xml.Linq;

namespace BorderBot
{
    public static class Program
    { 
        public static async Task Main()
        {
            string token = File.ReadAllText("./token.dat");

            BorderBotClient borderbot = new BorderBotClient();
            if (File.Exists("./storage.xml") == false)
            {
                borderbot.CreateNewStorage("./storage.xml");
            }
            borderbot.InitializeStorage("./storage.xml");
            await borderbot.InitializeClient(token);

            while (borderbot.IsActive)
                await Task.Delay(10);
        }
    }

    public class BorderBotClient
    {
        public bool IsActive { get; set; }
        public DiscordClient Client;
        public string StoragePath;
        public BorderStorage Storage;
        public async Task Client_Ready(DiscordClient sender, ReadyEventArgs e)
        {
            await Client.UpdateStatusAsync(new DiscordActivity("INVATE_LINK_TO_DISCORD_SERVER", ActivityType.Playing));
        }
        public async Task ParseCommand(DiscordClient sender, MessageCreateEventArgs e) => _ = Task.Run(async () =>
        {
            List<string> args = e.Message.Content.Split(' ').ToList();
            if (args.Count < 1) return;
            string cmd = args[0].ToUpperInvariant();
            if (cmd.StartsWith("&"))
            {
                cmd = cmd["&".Length..];
                args.RemoveAt(0);
                if (cmd == "LOCK")
                {
                    Storage.LogChannel = e.Message.Channel.Id;
                    DiscordChannel Channel = await Client.GetChannelAsync(Storage.LogChannel);
                    Channel.SendMessageAsync($"<#{Storage.LogChannel.ToString()}> установлен как лог-канал.");
                }
            }
            if (e.Author.IsBot || e.Author.IsSystem == true || e.Channel.Id == Storage.LogChannel || e.Message.MessageType == MessageType.GuildMemberJoin) return;
            else
            {
                Storage.Channel.Add(e.Message.Channel.Id);
                Storage.Message.Add(e.Message.Content);
                Storage.Author.Add(e.Message.Author.Id);
                Storage.MessageID.Add(e.Message.Id);
                Storage.MessageDeleted.Add(false);
                DiscordMessageBuilder dmb = new DiscordMessageBuilder();
                SaveStorage();
                Console.WriteLine($"New message! ID - {e.Message.Id.ToString()} Author - {e.Author.Id.ToString()} Channel - {e.Message.Channel.Id.ToString()} Time - {e.Message.CreationTimestamp.ToString()}");
                DiscordEmbedBuilder deb = new DiscordEmbedBuilder()
                {
                    Title = "``Новое сообщение``",
                    Description = $"`Автор -` <@{e.Message.Author.Id.ToString()}>" +
                    $"\n`Канал -` <#{e.Message.Channel.Id.ToString()}>" +
                    $"\n`Время -` {e.Message.CreationTimestamp.LocalDateTime.ToString()}" +
                    $"\n`ID -` {e.Message.Id.ToString()}" +
                    $"\n[`Гипер-ссылка`](<{e.Message.JumpLink.ToString()}>)" + " - " + $"[`Ответ гипер-ссылка`](<{e.Message.ReferencedMessage?.JumpLink.ToString()}>)" +
                    $"\n\n`{e.Message.Content}`"
                };
                DiscordChannel Channel = await Client.GetChannelAsync(Storage.LogChannel);
                await Channel.SendMessageAsync(deb.Build());
                foreach (var attachment in e.Message.Attachments)
                {
                    if (attachment.Url != null)
                    {
                        var req = WebRequest.Create(attachment.Url);
                        Stream stream = req.GetResponse().GetResponseStream();
                        dmb.WithFile(attachment.FileName, stream);
                        DiscordEmbedBuilder debFile = new DiscordEmbedBuilder()
                        {
                            Title = "``Вложение сообщения``",
                            Description = $"`Род. сообщение -` {e.Message.Id.ToString()}" +
                            $"\n`Название файла -` {attachment.FileName}" +
                            $"\n`Тип -` {attachment.MediaType}" +
                            $"\n[`URL`](<{attachment.Url}>)"
                        };
                        await Channel.SendMessageAsync(debFile.Build());
                        await Channel.SendMessageAsync(dmb);
                    }
                }
            }
        });

        public async  Task MessageUpdated(DiscordClient sender, MessageUpdateEventArgs e) => _ = Task.Run(async () =>
        {
            if (e.Author?.IsBot != false || e.Author.IsSystem == true || e.Channel.Id == Storage.LogChannel || e.Channel.IsThread == true) return;
            if (e.Message.IsEdited == true)
            {
                string ContentNow = e.Message.Content;
                int myIndex = Storage.MessageID.IndexOf(e.Message.Id);
                Storage.Message[myIndex] = ContentNow;
                SaveStorage();
                Console.WriteLine($"Edited message! ID - {e.Message.Id.ToString()} Author - {e.Author.Id.ToString()} Channel - {e.Message.Channel.Id.ToString()} Time - {e.Message.EditedTimestamp.ToString()}");
                DiscordEmbedBuilder deb = new DiscordEmbedBuilder()
                {
                    Title = $"``Изменение сообщения``",
                    Description = $"`Время -` {e.Message.EditedTimestamp.ToString()}" +
                    $"\n`ID -` {e.Message.Id.ToString()}" +
                    $"\n[`Гипер-ссылка`](<{e.Message.JumpLink.ToString()}>)" +
                    $"\n\n`{e.Message.Content}`"
                };
                DiscordChannel Channel = await Client.GetChannelAsync(Storage.LogChannel);
                await Channel.SendMessageAsync(deb.Build());
            }
        });

        public async Task MessageDeleted(DiscordClient sender, MessageDeleteEventArgs e) => _ = Task.Run(async () =>
        {
            int myIndex = Storage.MessageID.IndexOf(e.Message.Id);
            DiscordUser Author = await Client.GetUserAsync(Storage.Author[myIndex]);

            if (Author.IsBot == true || Author.IsSystem == true || Storage.Channel[myIndex] == Storage.LogChannel) return;

            bool Del = true;
            Storage.MessageDeleted[myIndex] = Del;
            SaveStorage();
            Console.WriteLine($"Deleted message! ID - {Storage.MessageID[myIndex].ToString()} Author - {Storage.Author[myIndex].ToString()} Channel - {Storage.Channel[myIndex].ToString()}");
            DiscordEmbedBuilder deb = new DiscordEmbedBuilder()
            {
                Title = $"``Удаление сообщения``",
                Description = $"`Автор -` <@{Storage.Author[myIndex].ToString()}>" +
                $"\n`ID -` {Storage.MessageID.ToString()}" +
                $"\n\n`{Storage.Message[myIndex]}`"
            };
            DiscordChannel Channel = await Client.GetChannelAsync(Storage.LogChannel);
            await Channel.SendMessageAsync(deb.Build());
        });

        public async Task MessageReactionAdded(DiscordClient sender, MessageReactionAddEventArgs e) => _ = Task.Run(async () =>
        {
            if (e.User.IsBot == true || e.Message.Channel.Id == Storage.LogChannel) return;
            Console.WriteLine($"Added reaction! ID - {e.Message.Id.ToString()} Author - {e.User.Id.ToString()} Channel - {e.Message.Channel.Id.ToString()}");
            DiscordEmbedBuilder deb = new DiscordEmbedBuilder()
            {
                Title = $"``Добавление реакции``",
                Description = $"`Автор сообщения -` <@{e.Message.Author.Id.ToString()}>" +
                $"\n`Канал -` <#{e.Message.Channel.Id.ToString()}>" +
                $"\n`ID -` {e.Message.Id.ToString()}" +
                $"\n[`Гипер-ссылка`](<{e.Message.JumpLink}>)" +
                $"\n`Автор реакции -` <@{e.User.Id}>" +
                $"\n`Эмодзи -` {e.Emoji.Name}" +
                $"\n\n`{e.Message.Content}`"
            };
            DiscordChannel Channel = await Client.GetChannelAsync(Storage.LogChannel);
            await Channel.SendMessageAsync(deb.Build());
        });

        public async Task MessageReactionRemoved(DiscordClient sender, MessageReactionRemoveEventArgs e) => _ = Task.Run(async () =>
        {
            if (e.User.IsBot == true || e.Message.Channel.Id == Storage.LogChannel) return;
            Console.WriteLine($"Removed reaction! ID - {e.Message.Id.ToString()} Author - {e.User.Id.ToString()} Channel - {e.Message.Channel.Id.ToString()}");
            DiscordEmbedBuilder deb = new DiscordEmbedBuilder()
            {
                Title = $"``Удаление реакции``",
                Description = $"`Автор сообщения -` <@{e.Message.Author.Id.ToString()}>" +
                $"\n`Канал -` <#{e.Message.Channel.Id.ToString()}>" +
                $"\n`ID -` {e.Message.Id.ToString()}" +
                $"\n[`Гипер-ссылка`](<{e.Message.JumpLink}>)" +
                $"\n`Автор реакции -` <@{e.User.Id}>" +
                $"\n`Эмодзи -` {e.Emoji.Name}" +
                $"\n\n`{e.Message.Content}`"
            };
            DiscordChannel Channel = await Client.GetChannelAsync(Storage.LogChannel);
            await Channel.SendMessageAsync(deb.Build());
        });

        public async Task GuildMemberAdded(DiscordClient sender, GuildMemberAddEventArgs e) => _ = Task.Run(async () =>
        {
            Console.WriteLine($"Added member! ID - {e.Member.Id.ToString()} Time - {e.Guild.JoinedAt.ToString()}");
            DiscordEmbedBuilder deb = new DiscordEmbedBuilder()
            {
                Title = $"``Заход на сервер``",
                Description = $"`Автор -` <@{e.Member.Id.ToString()}>" +
                $"\n`Подтвержден -` <{e.Member.Verified.ToString()}>" +
                $"\n`Время -` <#{e.Guild.JoinedAt.ToString()}>"
            };
            DiscordChannel Channel = await Client.GetChannelAsync(Storage.LogChannel);
            await Channel.SendMessageAsync(deb.Build());
        });

        public async Task GuildMemberRemoved(DiscordClient sender, GuildMemberRemoveEventArgs e) => _ = Task.Run(async () =>
        {
            Console.WriteLine($"Removed member! ID - {e.Member.Id.ToString()}");
            DiscordEmbedBuilder deb = new DiscordEmbedBuilder()
            {
                Title = $"``Выход с сервера``",
                Description = $"`Автор -` <@{e.Member.Id.ToString()}>" +
                $"\n`Подтвержден -` <{e.Member.Verified.ToString()}>"
            };
            DiscordChannel Channel = await Client.GetChannelAsync(Storage.LogChannel);
            await Channel.SendMessageAsync(deb.Build());
        });

        public async Task ThreadCreated(DiscordClient sender, Thread​Create​Event​Args e) => _ = Task.Run(async () =>
        {
            if (e.Parent.Id == Storage.LogChannel) return;
            Console.WriteLine($"Created new thread! ID - {e.Thread.Id.ToString()} Name - {e.Thread.Name} Author - {e.Thread.CreatorId.ToString()} Channel - {e.Parent.Id.ToString()} Time - {e.Thread.CreationTimestamp.ToString()}");
            DiscordEmbedBuilder deb = new DiscordEmbedBuilder()
            {
                    Title = $"``Создание ветки``",
                    Description = $"`Название -` {e.Thread.Name.ToString()}" +
                    $"\n`Автор -` <@{e.Thread.CreatorId.ToString()}>" +
                    $"\n`Время -` {e.Thread.CreationTimestamp.ToString()}" +
                    $"\n`Канал -`<#{e.Thread.Id.ToString()}>"
            };
            DiscordChannel Channel = await Client.GetChannelAsync(Storage.LogChannel);
            await Channel.SendMessageAsync(deb.Build());
        });

        public async Task ThreadDeleted(DiscordClient sender, ThreadDeleteEventArgs e) => _ = Task.Run(async () =>
        {
            if (e.Parent.Id == Storage.LogChannel) return;
            Console.WriteLine($"Deleted thread! ID - {e.Thread.Id.ToString()} Name - {e.Thread.Name} Author - {e.Thread.CreatorId.ToString()} Channel - {e.Parent.Id.ToString()}");
            DiscordEmbedBuilder deb = new DiscordEmbedBuilder()
            {
                Title = $"``Удаление ветки``",
                Description = $"`Название -` {e.Thread.Name.ToString()}" +
                    $"\n`Автор -` <@{e.Thread.CreatorId.ToString()}>" +
                    $"\n`Канал -`<#{e.Thread.Id.ToString()}>"
            };
            DiscordChannel Channel = await Client.GetChannelAsync(Storage.LogChannel);
            await Channel.SendMessageAsync(deb.Build());
        });

        public async Task ThreadMembersUpdated(DiscordClient sender, ThreadMembersUpdateEventArgs e) => _ = Task.Run(async () =>
        {
            DiscordEmbedBuilder deb = new DiscordEmbedBuilder()
            {
                Title = $"``Члены ветки``",
                Description = $"`Название -` {e.Thread.Name.ToString()}" +
                    $"\n`Автор -` <@{e.Thread.CreatorId.ToString()}>" +
                    $"\n`Канал -`<#{e.Thread.Id.ToString()}>" +
                    $"\n`Добавленые члены -`<{e.AddedMembers.Count.ToString()}>" +
                    $"\n`Удаленные члены -`<{e.RemovedMembers.Count.ToString()}>" +
                    $"\n`Количество членов -`<{e.Thread.MemberCount.ToString()}>"
            };
            DiscordChannel Channel = await Client.GetChannelAsync(Storage.LogChannel);
            await Channel.SendMessageAsync(deb.Build());
        });

        public void InitializeStorage(string filePath)
        {
            StoragePath = filePath;
            using (XmlReader reader = XmlReader.Create(filePath))
            {
                XmlSerializer ser = new XmlSerializer(typeof(BorderStorage));
                Storage = (BorderStorage)ser.Deserialize(reader);
            }
            Console.WriteLine("Initialize storage!");
        }

        public void CreateNewStorage(string filePath)
        {
            StoragePath = filePath;
            Storage = new BorderStorage();
            using (XmlWriter writer = XmlWriter.Create(StoragePath))
            {
                XmlSerializer ser = new XmlSerializer(typeof(BorderStorage));
                ser.Serialize(writer, Storage);
            }
            Console.WriteLine("New storage created!");
        }

        public void SaveStorage()
        {
            using (XmlWriter writer = XmlWriter.Create(StoragePath))
            {
                XmlSerializer ser = new XmlSerializer(typeof(BorderStorage));
                ser.Serialize(writer, Storage);
            }
            Console.WriteLine("Storage save!");
        }

        public async Task InitializeClient(string token)
        {
            Client = new DiscordClient(new DiscordConfiguration { Token = token });
            Client.MessageCreated += ParseCommand;
            Client.MessageUpdated += MessageUpdated;
            Client.MessageDeleted += MessageDeleted;
            Client.MessageReactionAdded += MessageReactionAdded;
            Client.MessageReactionRemoved += MessageReactionRemoved;
            Client.GuildMemberAdded += GuildMemberAdded;
            Client.GuildMemberRemoved += GuildMemberRemoved;
            Client.ThreadCreated += ThreadCreated;
            Client.ThreadDeleted += ThreadDeleted;
            Client.ThreadMembersUpdated += ThreadMembersUpdated;
            Client.Ready += Client_Ready;
            await Client.ConnectAsync();
            IsActive = true;
        }
    }

    public class BorderStorage
    {
        public List<ulong> Author = new List<ulong>();
        public List<ulong> Channel = new List<ulong>();
        public List<string> Message = new List<string>();
        public List<ulong> MessageID = new List<ulong>();
        public List<bool> MessageDeleted = new List<bool>();
        public ulong LogChannel;
    }
}
