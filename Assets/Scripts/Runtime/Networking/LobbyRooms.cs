using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading;
using Cysharp.Threading.Tasks;

namespace Zelda.Client
{
    public sealed partial class LobbyClient
    {
        public const int BattleRoyaleMinPlayers = 2;
        public const int BattleRoyaleMaxPlayers = 10;

        public async UniTask<LobbyRoomSummary[]> ListRoomsAsync(CancellationToken cancellationToken = default)
        {
            string json = await SendAsync("/rooms", "GET", 200, null,
                RequireSession().accessToken, cancellationToken);
            // JsonUtility 不直接读取顶层数组，包装只发生在客户端解码边界。
            if (string.IsNullOrWhiteSpace(json) || !json.TrimStart().StartsWith("[", StringComparison.Ordinal))
                throw InvalidResponse();
            RoomList response = ReadJson<RoomList>("{\"rooms\":" + json + "}");
            if (response?.rooms == null) throw InvalidResponse();
            var ids = new HashSet<Guid>();
            foreach (LobbyRoomSummary room in response.rooms)
            {
                if (room == null) throw InvalidResponse();
                ValidateRoomHeader(room.roomId, room.name, room.hostAccountId, room.maxPlayers,
                    room.state, room.matchId);
                if (room.playerCount < 1 || room.playerCount > room.maxPlayers
                    || !ids.Add(Guid.Parse(room.roomId))) throw InvalidResponse();
            }
            return response.rooms;
        }

        public async UniTask<LobbyRoom> GetMyRoomAsync(CancellationToken cancellationToken = default)
        {
            LobbySession session = RequireSession();
            string json = await SendAsync("/rooms/me", "GET", 200, null, session.accessToken, cancellationToken);
            MyRoom response = ReadJson<MyRoom>(json);
            if (response == null) throw InvalidResponse();
            if (response.room != null) ValidateRoom(response.room, session.accountId);
            return response.room;
        }

        public async UniTask<LobbyRoom> GetRoomAsync(string roomId, CancellationToken cancellationToken = default)
        {
            string path = RoomPath(roomId);
            string json = await SendAsync(path, "GET", 200, null, RequireSession().accessToken, cancellationToken);
            LobbyRoom room = ReadRoom(json);
            if (Guid.Parse(room.roomId) != Guid.Parse(roomId)) throw InvalidResponse();
            return room;
        }

        public async UniTask<LobbyRoom> CreateRoomAsync(string name, int maxPlayers = BattleRoyaleMaxPlayers,
            CancellationToken cancellationToken = default)
        {
            LobbySession session = RequireSession();
            string json = await SendAsync("/rooms", "POST", 201,
                new CreateRoomRequest { name = name, maxPlayers = maxPlayers }, session.accessToken, cancellationToken);
            LobbyRoom room = ReadRoom(json, session.accountId);
            if (room.hostAccountId != session.accountId) throw InvalidResponse();
            return room;
        }

        public async UniTask<LobbyRoom> JoinRoomAsync(string roomId, CancellationToken cancellationToken = default)
        {
            LobbySession session = RequireSession();
            string json = await SendAsync(RoomPath(roomId) + "/join", "POST", 200,
                null, session.accessToken, cancellationToken);
            LobbyRoom room = ReadRoom(json, session.accountId);
            if (Guid.Parse(room.roomId) != Guid.Parse(roomId)) throw InvalidResponse();
            return room;
        }

        public async UniTask LeaveRoomAsync(string roomId, CancellationToken cancellationToken = default)
        {
            await SendAsync(RoomPath(roomId) + "/leave", "POST", 204,
                null, RequireSession().accessToken, cancellationToken);
        }

        public async UniTask ReturnFromBattleAsync(string roomId, string matchId,
            CancellationToken cancellationToken = default)
        {
            if (!IsGuid(matchId)) throw new ArgumentException("比赛标识必须为有效的 GUID。", nameof(matchId));
            await SendAsync(RoomPath(roomId) + "/return", "POST", 204,
                new ReturnBattleRequest { matchId = Guid.Parse(matchId).ToString("D") },
                RequireSession().accessToken, cancellationToken);
        }

        public async UniTask<LobbyRoom> SetReadyAsync(string roomId, bool isReady,
            CancellationToken cancellationToken = default)
        {
            LobbySession session = RequireSession();
            string json = await SendAsync(RoomPath(roomId) + "/ready", "POST", 200,
                new ReadyRoomRequest { isReady = isReady }, session.accessToken, cancellationToken);
            LobbyRoom room = ReadRoom(json, session.accountId);
            if (Guid.Parse(room.roomId) != Guid.Parse(roomId)) throw InvalidResponse();
            return room;
        }

        public async UniTask<LobbyBattleConnection> StartRoomAsync(string roomId,
            CancellationToken cancellationToken = default)
        {
            string json = await SendAsync(RoomPath(roomId) + "/start", "POST", 200,
                null, RequireSession().accessToken, cancellationToken);
            LobbyBattleConnection connection = ReadJson<LobbyBattleConnection>(json);
            ValidateConnection(connection);
            return connection;
        }

        public async UniTask StopRoomAsync(string roomId, CancellationToken cancellationToken = default)
        {
            await SendAsync(RoomPath(roomId) + "/stop", "POST", 204,
                null, RequireSession().accessToken, cancellationToken);
        }

        public async UniTask<LobbyBattleJoinInfo> GetBattleJoinInfoAsync(string roomId,
            CancellationToken cancellationToken = default)
        {
            LobbySession session = RequireSession();
            string json = await SendAsync(RoomPath(roomId) + "/battle", "GET", 200,
                null, session.accessToken, cancellationToken);
            LobbyBattleJoinInfo info = ReadJson<LobbyBattleJoinInfo>(json);
            ValidateConnection(info);
            if (info.accountId != session.accountId || info.joinTicket == null || info.joinTicket.Length != 43)
                throw InvalidResponse();
            foreach (char character in info.joinTicket)
                if (!(character >= 'A' && character <= 'Z') && !(character >= 'a' && character <= 'z')
                    && !(character >= '0' && character <= '9') && character != '-' && character != '_')
                    throw InvalidResponse();
            return info;
        }

        private static string RoomPath(string roomId)
        {
            if (!IsGuid(roomId)) throw new ArgumentException("房间标识必须为有效的 GUID。", nameof(roomId));
            return "/rooms/" + Uri.EscapeDataString(Guid.Parse(roomId).ToString("D"));
        }

        private static LobbyRoom ReadRoom(string json, long memberAccountId = 0)
        {
            LobbyRoom room = ReadJson<LobbyRoom>(json);
            ValidateRoom(room, memberAccountId);
            return room;
        }

        private static void ValidateRoom(LobbyRoom room, long memberAccountId = 0)
        {
            if (room == null) throw InvalidResponse();
            ValidateRoomHeader(room.roomId, room.name, room.hostAccountId, room.maxPlayers, room.state, room.matchId);
            if (room.members == null || room.members.Length < 1 || room.members.Length > room.maxPlayers)
                throw InvalidResponse();
            var ids = new HashSet<long>();
            foreach (LobbyRoomMember member in room.members)
            {
                if (member == null || member.accountId <= 0 || string.IsNullOrWhiteSpace(member.username)
                    || !ids.Add(member.accountId)) throw InvalidResponse();
            }
            if (!ids.Contains(room.hostAccountId) || memberAccountId != 0 && !ids.Contains(memberAccountId))
                throw InvalidResponse();
        }

        private static void ValidateRoomHeader(string roomId, string name, long hostAccountId,
            int maxPlayers, string state, string matchId)
        {
            if (!IsGuid(roomId) || string.IsNullOrWhiteSpace(name) || name.Length > 32 || hostAccountId <= 0
                || maxPlayers < BattleRoyaleMinPlayers || maxPlayers > BattleRoyaleMaxPlayers
                || state != "waiting" && state != "starting" && state != "inBattle"
                || (state == "waiting" ? !string.IsNullOrEmpty(matchId) : !IsGuid(matchId)))
                throw InvalidResponse();
            foreach (char character in name)
                if (char.IsControl(character)) throw InvalidResponse();
        }

        private static void ValidateConnection(LobbyBattleConnection connection)
        {
            if (connection == null || !IsGuid(connection.matchId)
                || string.IsNullOrWhiteSpace(connection.host) || Uri.CheckHostName(connection.host) == UriHostNameType.Unknown
                || connection.port < 1 || connection.port > ushort.MaxValue || connection.protocolVersion < 1
                || connection.configHash == null || connection.configHash.Length != 64
                || !DateTimeOffset.TryParse(connection.expiresAtUtc, CultureInfo.InvariantCulture,
                    DateTimeStyles.None, out DateTimeOffset expiresAt) || expiresAt.Offset != TimeSpan.Zero)
                throw InvalidResponse();
            foreach (char character in connection.configHash)
                if (!(character >= '0' && character <= '9') && !(character >= 'a' && character <= 'f')
                    && !(character >= 'A' && character <= 'F')) throw InvalidResponse();
            if (expiresAt <= DateTimeOffset.UtcNow)
                throw new LobbyApiException(409, "battle_not_ready", "本场入场凭证已过期，无法进入本场。");
        }

        private static bool IsGuid(string value) => Guid.TryParse(value, out Guid guid) && guid != Guid.Empty;

        [Serializable]
        private sealed class RoomList
        {
            public LobbyRoomSummary[] rooms = null;
        }

        [Serializable]
        private sealed class MyRoom
        {
            public LobbyRoom room = null;
        }

        [Serializable]
        private sealed class CreateRoomRequest
        {
            public string name;
            public int maxPlayers;
        }

        [Serializable]
        private sealed class ReadyRoomRequest
        {
            public bool isReady;
        }

        [Serializable]
        private sealed class ReturnBattleRequest
        {
            public string matchId;
        }
    }

    [Serializable]
    public sealed class LobbyRoomSummary
    {
        public string roomId;
        public string name;
        public long hostAccountId;
        public int playerCount;
        public int maxPlayers;
        public string state;
        public string matchId;
    }

    [Serializable]
    public sealed class LobbyRoom
    {
        public string roomId;
        public string name;
        public long hostAccountId;
        public int maxPlayers;
        public string state;
        public string matchId;
        public LobbyRoomMember[] members;
    }

    [Serializable]
    public sealed class LobbyRoomMember
    {
        public long accountId;
        public string username;
        public bool isReady;
    }

    [Serializable]
    public class LobbyBattleConnection
    {
        public string matchId;
        public string host;
        public int port;
        public string configHash;
        public int protocolVersion;
        public string expiresAtUtc;
    }

    [Serializable]
    public sealed class LobbyBattleJoinInfo : LobbyBattleConnection
    {
        public long accountId;
        public string joinTicket;
    }
}
