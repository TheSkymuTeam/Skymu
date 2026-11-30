/*==========================================================*/
// Copyright © The Skymu Team and other contributors.
// For any inquiries or concerns, email contact@skymu.app.
/*==========================================================*/
// Modification or redistribution of this code is governed
// by the terms set out in the project license agreement.
// If you do not comply with those terms, you may not
// modify or distribute any original code from the project.
/*==========================================================*/
// License: https://skymu.app/legal/license
// SPDX-License-Identifier: AGPL-3.0-or-later
/*==========================================================*/

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using ToxOO;
using Yggdrasil;
using Yggdrasil.Bottles;
using Yggdrasil.Models;
using Yggdrasil.Enumerations;
using static Tox.Helper;
using static ToxCore;

namespace Tox
{
    class Callbacks
    {
        const string FILE_NOT_SUPPORTED = "Hey, sorry but this client does not support file transfers. It will be automatically cancelled.";
        const int MaxTransfers = 64;

        internal void Dispose()
        {
            _OnConnectionStatus = null;
            #region friend
            _OnFriendName = null;
            _OnFriendStatusMessage = null;
            _OnFriendStatus = null;
            _OnFriendConnectionStatus = null;
            _OnFriendTyping = null;
            _OnFriendReadReceipt = null;
            _OnFriendRequest = null;
            _OnFriendMessage = null;
            _OnFriendLosslessPacket = null;
            #endregion
            #region file
            _OnFileRecvControl = null;
            _OnFileRecv = null;
            _OnFileRecvChunk = null;
            #endregion
            #region conference
            _OnConferenceConnected = null;
            _OnConferenceMessage = null;
            _OnConferencePeerName = null;
            _OnConferencePeerListChanged = null;
            #endregion
            #region av
            _OnCall = null;
            _OnCallState = null;
            _OnAudioReceiveFrame = null;
            _OnVideoReceiveFrame = null;
            #endregion
            #region group
            _OnGroupInvite = null;
            _OnGroupSelfJoin = null;
            #endregion
        }
        internal void Init(ToxOO.Tox tox, IntPtr user_data, IntPtr av)
        {
            _OnConnectionStatus = OnConnectionStatus; tox.selfConnectionStatus = _OnConnectionStatus;
            #region friend
            _OnFriendName = OnFriendName; tox.friendName = _OnFriendName;
            _OnFriendStatusMessage = OnFriendStatusMessage; tox.friendStatusMessage = _OnFriendStatusMessage;
            _OnFriendStatus = OnFriendStatus; tox.friendStatus = _OnFriendStatus;
            _OnFriendConnectionStatus = OnFriendConnectionStatus; tox.friendConnectionStatus = _OnFriendConnectionStatus;
            _OnFriendTyping = OnFriendTyping; tox.friendTyping = _OnFriendTyping;
            _OnFriendReadReceipt = OnFriendReadReceipt; tox.friendReadReceipt = _OnFriendReadReceipt;
            _OnFriendRequest = OnFriendRequest; tox.friendRequest = _OnFriendRequest;
            _OnFriendMessage = OnFriendMessage; tox.friendMessage = _OnFriendMessage;
            _OnFriendLosslessPacket = OnFriendLosslessPacket; tox.friendLosslessPacket = _OnFriendLosslessPacket;
            #endregion
            #region file
            _OnFileRecvControl = OnFileRecvControl; tox_callback_file_recv_control(tox.ptr, _OnFileRecvControl);
            _OnFileChunkRequest = OnFileChunkRequest; tox_callback_file_chunk_request(tox.ptr, _OnFileChunkRequest);
            _OnFileRecv = OnFileRecv; tox_callback_file_recv(tox.ptr, _OnFileRecv);
            _OnFileRecvChunk = OnFileRecvChunk; tox_callback_file_recv_chunk(tox.ptr, _OnFileRecvChunk);
            #endregion
            #region conference
            _OnConferenceConnected = OnConferenceConnected; tox.conferenceConnected = _OnConferenceConnected;
            _OnConferenceMessage = OnConferenceMessage; tox.conferenceMessage = _OnConferenceMessage;
            _OnConferenceTitle = OnConferenceTitle; tox.conferenceTitle = _OnConferenceTitle;
            _OnConferencePeerName = OnConferencePeerName; tox.conferencePeerName = _OnConferencePeerName;
            _OnConferencePeerListChanged = OnConferencePeerListChanged; tox.conferencePeerListChanged = _OnConferencePeerListChanged;
            #endregion
            #region av
            _OnCall = OnCall; toxav_callback_call(av, _OnCall, user_data);
            _OnCallState = OnCallState; toxav_callback_call_state(av, _OnCallState, user_data);
            _OnAudioReceiveFrame = OnAudioReceiveFrame; toxav_callback_audio_receive_frame(av, _OnAudioReceiveFrame, user_data);
            _OnVideoReceiveFrame = OnVideoReceiveFrame; toxav_callback_video_receive_frame(av, _OnVideoReceiveFrame, user_data);
            #endregion
            #region group
            //_OnGroupInvite = OnGroupInvite; tox_callback_group_invite(tox.ptr, _OnGroupInvite);
            _OnGroupSelfJoin = OnGroupSelfJoin; tox_callback_group_self_join(tox.ptr, _OnGroupSelfJoin);
            #endregion
        }

        static void OnLog(IntPtr tox, Tox_Log_Level level, string file, UInt32 line, string func, string message, IntPtr user_data)
        {
            // Maybe: Uncomment: if (level == Tox_Log_Level.TRACE || level == Tox_Log_Level.DEBUG) return;
            Debug.WriteLine($"Tox: [{level}] {func}: {message} ({file}:{line})");
        }
        public tox_log_cb OnLogPtr = OnLog;

        #region self, core

        tox_self_connection_status_cb _OnConnectionStatus;
        void OnConnectionStatus(IntPtr tox, Tox_Connection status, IntPtr user_data)
        {
            var core = GC(user_data);
            Debug.WriteLine($"Tox: Got connection status {status}");
            if (status == Tox_Connection.NONE)
                core._currentUser.ConnectionStatus = PresenceStatus.Offline;
            else
                core._currentUser.ConnectionStatus = MapStatus(core.tox.status);
        }

        #endregion

        #region friend stuff

        #region info

        tox_friend_name_cb _OnFriendName;
        void OnFriendName(IntPtr tox, UInt32 fid, string name, UIntPtr length, IntPtr user_data)
        {
            Core core = GC(user_data);
            core.friends[fid].DisplayName = name;
            core.SAVE();
        }

        tox_friend_status_message_cb _OnFriendStatusMessage;
        void OnFriendStatusMessage(IntPtr tox, UInt32 fid, string message, UIntPtr length, IntPtr user_data)
        {
            Core core = GC(user_data);
            core.friends[fid].Status = message;
            core.SAVE();
        }


        tox_friend_status_cb _OnFriendStatus;
        void OnFriendStatus(IntPtr tox, UInt32 fid, Tox_User_Status status, IntPtr user_data)
        {
            Core core = GC(user_data);
            core.friends[fid].ConnectionStatus = MapStatus(status);
            core.SAVE();
        }

        tox_friend_connection_status_cb _OnFriendConnectionStatus;
        void OnFriendConnectionStatus(IntPtr tox, UInt32 fid, Tox_Connection connection_status, IntPtr user_data)
        {
            Core core = GC(user_data);
            if (connection_status != Tox_Connection.NONE)
            {
                if (!core.pfpSent.ContainsKey(fid))
                {
                    core.pfpSent.TryAdd(fid, 0);
                    byte[] pfp = core._currentUser?.Avatar;
                    if (pfp != null && pfp.Length > 0)
                    {
                        Debug.WriteLine($"Tox: Sending my PFP to {fid} as a {connection_status} connection was established");
                        byte[] hash = new byte[tox_hash_length()];
                        tox_hash(hash, pfp, (UIntPtr)pfp.Length);
                        UInt32 trid = tox_file_send(tox, fid, Tox_File_Kind.AVATAR, (UInt64)pfp.Length, 0, Encoding.ASCII.GetString(hash), (UIntPtr)tox_hash_length(), out var _);
                        core.UnregisterTransfer(trid);
                        if (!core.TryRegisterTransfer(trid, pfp, Tox_File_Kind.AVATAR, "", MaxTransfers))
                            tox_file_control(tox, fid, trid, Tox_File_Control.CANCEL, out _);
                    }
                }
                if (core.pendingSendFriend.TryGetValue(fid, out var ls))
                {
                    var f = new Friend(tox, fid);
                    bool fail = false;
                    var sucs = new List<(Tox_Message_Type, string)>();
                    UInt32? addedId = null;
                    lock (ls)
                        foreach (var msg in ls)
                        {
                            var mid = f.SendMessage(msg.type, msg.text);
                            if (mid == null)
                            { fail = true; break; }
                            else
                            {
                                if (msg.type == Tox_Message_Type.ACTION)
                                    core.messages[(UInt32)mid] = new ActionMessage(mid + "_" + GUID(), core._currentUser, TIME(), msg.text);
                                else
                                    core.messages[(UInt32)mid] = new Message(mid + "_" + GUID(), core._currentUser, TIME(), msg.text);
                                addedId = (UInt32)mid;
                                sucs.Add(msg);
                            }
                        }
                        TrimDictionary(core.messages, 500, addedId ?? default);
                    foreach (var msg in sucs)
                        ls.Remove(msg);
                    if (!fail)
                        lock (ls)
                            core.pendingSendFriend.TryRemove(fid, out _);
                }
            }
            else
            {
                Debug.WriteLine($"Tox: Connection with {fid} got terminated");
                core.friends[fid].ConnectionStatus = PresenceStatus.Offline;
            }
            core.SAVE();
        }

        #endregion

        tox_friend_typing_cb _OnFriendTyping;
        void OnFriendTyping(IntPtr tox, UInt32 fid, bool typing, IntPtr user_data)
        {
            var fids = fid.ToString();
            var core = GC(user_data);
            var f = core.friends[fid];
            if (core.activecid == fids)
                if (typing)
                    core.TypingUsersList.Add(f);
                else
                    core.TypingUsersList.Remove(f);
        }   

        // TODO: friend_read_receipt
        tox_friend_read_receipt_cb _OnFriendReadReceipt;
        void OnFriendReadReceipt(IntPtr tox, UInt32 fid, UInt32 mid, IntPtr user_data)
        {
            var core = GC(user_data);
            if (core.messages.TryGetValue(mid, out var message))
            {
                core.messages.TryRemove(mid, out _);
                message.Time = TIME();
                core.UCP(_ => core.RaiseMessageEvent(new MessageRecievedBottle(BATS(new Friend(tox, fid).publicKey), message, false)));
            }
            else
                Debug.WriteLine($"Tox: Got read receipt by {fid}, {mid} but message does not exist");
            core.SAVE();
        }

        tox_friend_request_cb _OnFriendRequest;
        void OnFriendRequest(IntPtr tox, IntPtr public_key, string message, UIntPtr length, IntPtr user_data)
        {
            var core = GC(user_data);
            var pkey = new byte[Size.publicKey];
            Marshal.Copy(public_key, pkey, 0, pkey.Length);
            if (core.tox.FriendByPublicKey(pkey) != null)
            {
                Debug.WriteLine("Tox: Got friend request from an already added friend");
                var fid = core.tox.FriendAdd(pkey);
                core.SAVE();
                return;
            }
            core.SYN(new DialogBottle(
                DialogType.Choice,
                $"Do you want to accept the friend request from {BATS(pkey)} with the message: {message}",
                accept =>
                {
                    if (!accept) return null;
                    var fid = core.tox.FriendAdd(pkey);
                    core.SAVE();
                    var bpkey = BATS(pkey);
                    var f = new User(bpkey, bpkey, bpkey);
                    var dm = new DirectMessage(f, 0, BATS(pkey));
                    core.friends[fid] = f;
                    core.LIST(new ListItemUpdatedBottle(ListType.Contacts, dm));
                    core.LIST(new ListItemUpdatedBottle(ListType.Conversations, dm));
                    return null;
                }
            ));
        }

        tox_friend_message_cb _OnFriendMessage;
        void OnFriendMessage(IntPtr tox, UInt32 fid, Tox_Message_Type type, string msg, UIntPtr length, IntPtr user_data)
        {
            var core = GC(user_data);
            Message message;
            if (type == Tox_Message_Type.ACTION)
                message = new ActionMessage($"{fid}_{GUID()}", core.friends[fid], TIME(), msg);
            else
                message = new Message($"{fid}_{GUID()}", core.friends[fid], TIME(), msg);
            core.UCP(_ =>
                core.RaiseMessageEvent(new MessageRecievedBottle(BATS(new Friend(tox, fid).publicKey), message, false))
            );
            core.SAVE();
        }

        // TODO: lossy_packet

        tox_friend_lossless_packet_cb _OnFriendLosslessPacket;
        void OnFriendLosslessPacket(IntPtr tox, UInt32 fid, IntPtr d, UIntPtr length, IntPtr user_data)
        {
            var data = new byte[(int)length];
            Marshal.Copy(d, data, 0, (int)length);
            if (data.Equals(Encoding.UTF8.GetBytes("PING")))
                tox_friend_send_lossless_packet(tox, fid, Encoding.UTF8.GetBytes("PONG"), (UIntPtr)4, out _);
        }

        #endregion

        #region file

        tox_file_recv_control_cb _OnFileRecvControl;
        void OnFileRecvControl(IntPtr tox, UInt32 friend_number, UInt32 file_number, Tox_File_Control control, IntPtr user_data)
        {
            var core = GC(user_data);
            Debug.WriteLine($"Tox: File {file_number} by/at {friend_number} got new state of {control}");
            switch (control)
            {
                case Tox_File_Control.CANCEL:
                    core.UnregisterTransfer(file_number);
                    break;
            }
        }

        tox_file_chunk_request_cb _OnFileChunkRequest;
        void OnFileChunkRequest(IntPtr tox, UInt32 fid, UInt32 file_number, UInt64 position, UIntPtr length, IntPtr user_data)
        {
            var core = GC(user_data);
            if (!core.TryGetTransfer(file_number, out var transfer, out _))
            {
                Debug.WriteLine($"Tox: File {file_number} is no longer registered as transfering locally, but a chunk was requested");
                return;
            }

            var chunk = new byte[(int)length];
            Array.Copy(transfer, (int)position, chunk, 0, (int)length);
            tox_file_send_chunk(tox, fid, file_number, position, chunk, length, out var err);
            if (err != Tox_Err_File_Send_Chunk.OK)
                Debug.WriteLine($"Tox: Something went wrong sending file {file_number} to {fid}: {PTSA(tox_err_file_send_chunk_to_string(err))}");
            else if (position + length.ToUInt64() >= (ulong)transfer.Length)
            {
                core.UnregisterTransfer(file_number);
            }
        }

        tox_file_recv_cb _OnFileRecv;
        async void OnFileRecv(IntPtr tox, UInt32 fid, UInt32 file_number, Tox_File_Kind kind, UInt64 file_size, string filename, UIntPtr filename_length, IntPtr user_data)
        {
            var core = GC(user_data);
            Debug.WriteLine($"Tox: Got file {file_number} of kind {kind} from {fid} with {file_size} bytes as the length");
            if (kind == Tox_File_Kind.AVATAR)
            {
                var friend = core.friends[fid];
                if (file_size == 0)
                { // no pfp anymore (unoriginal af) 
                    core.friends[fid].Avatar = null;
                    return;
                }
                else if (friend.Avatar != null)
                {
                    var hash = new byte[tox_hash_length()];
                    tox_hash(hash, friend.Avatar, (UIntPtr)friend.Avatar.Length);
                    if (BATS(hash) == filename)
                    { // cache hit
                        tox_file_control(tox, fid, file_number, Tox_File_Control.CANCEL, out _);
                        return;
                    }
                }
                if (core.transfers.Count >= MaxTransfers)
                {
                    tox_file_control(tox, fid, file_number, Tox_File_Control.CANCEL, out _);
                    return;
                }
                if (!tox_file_control(tox, fid, file_number, Tox_File_Control.RESUME, out var err))
                { // accept!
                    core.ERR($"Tox: Error accepting the avatar: {PTSA(tox_err_file_control_to_string(err))}");
                    return;
                }
                if (!core.TryRegisterTransfer(file_number, new byte[file_size], kind, "", MaxTransfers))
                    tox_file_control(tox, fid, file_number, Tox_File_Control.CANCEL, out _);
            }
            else
            {
                var sfid = fid.ToString();
                var f = core.tox.GetFriend(fid);
                Message message = new Message($"{sfid}_{GUID()}",
                    core.friends[f.id],
                    TIME(),
                    $"I have tried to send you a file {filename}, but the Tox plugin currently does not support that.");
                core.RaiseMessageEvent(new MessageRecievedBottle(fid.ToString(), message, false));
                tox_file_control(tox, fid, file_number, Tox_File_Control.CANCEL, out _);
                f.SendMessage(Tox_Message_Type.NORMAL, FILE_NOT_SUPPORTED);
            }
        }

        tox_file_recv_chunk_cb _OnFileRecvChunk;
        void OnFileRecvChunk(IntPtr tox, UInt32 fid, UInt32 file_number, UInt64 position, IntPtr data, UIntPtr length, IntPtr user_data)
        {
            var core = GC(user_data);
            if (!core.TryGetTransfer(file_number, out var bdata, out var info))
            {
                Debug.WriteLine($"Tox: File {file_number} is not known");
                return;
            }


            if (length == UIntPtr.Zero)
            {
                Debug.WriteLine($"Tox: File {file_number} has finished transfering");
                if (info.kind == Tox_File_Kind.AVATAR)
                {
                    Debug.WriteLine("Tox: Got profile picture");
                    var avatar_cache_dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "tox", "avatars");
                    if (!Directory.Exists(avatar_cache_dir)) Directory.CreateDirectory(avatar_cache_dir);

                    var pkey = BATS(core.tox.GetFriend(fid).publicKey);

                    File.WriteAllBytes(Path.Combine(avatar_cache_dir, pkey + ".png"), bdata);
                    core.UCP(_ =>
                    {
                        foreach (var f in core.friends)
                            if (f.Key == fid)
                                f.Value.Avatar = bdata;
                    });
                }
                core.UnregisterTransfer(file_number);
                return;
            }

            try
            {
                Marshal.Copy(data, bdata, (int)position, (int)length);
            }
            catch (ArgumentException)
            {
                tox_file_control(tox, fid, file_number, Tox_File_Control.CANCEL, out _);
                core.UnregisterTransfer(file_number);
                Debug.WriteLine($"Tox: File {file_number} by {fid} got cancelled because of an invalid chunk position or length. The source might sent a shorter file_length than expected.");
                Debug.WriteLine($"Tox: File size: {bdata.Length}, chunk size: {length}, position: {position}");
            }
        }

        #endregion

        #region conference

        // TODO SOONISH: conference_invite - should be added soon

        // TODO LATER: conference_connected - not useful as of now

        tox_conference_connected_cb _OnConferenceConnected;
        void OnConferenceConnected(IntPtr tox, UInt32 cid, IntPtr user_data)
        {
            var core = GC(user_data);
            if (core.pendingSendConference.TryGetValue(cid, out var ls))
            {
                var c = new Conference(tox, cid);
                bool fail = false;
                var sucs = new List<(Tox_Message_Type, string)>();
                lock (ls)
                    foreach (var msg in ls)
                    {
                        var ok = c.sendMessage(msg.type, msg.text);
                        if (!ok)
                        { fail = true; break; }
                        else
                        {
                            Message message;
                            if (msg.type == Tox_Message_Type.ACTION)
                                message = new ActionMessage(GUID(), core._currentUser, TIME(), msg.text);
                            else
                                message = new Message(GUID(), core._currentUser, TIME(), msg.text);
                            core.UCP(_ =>
                                core.RaiseMessageEvent(new MessageRecievedBottle(BATS(c.cid), message, false))
                            );
                            sucs.Add(msg);
                        }
                    }
                foreach (var msg in sucs)
                    ls.Remove(msg);
                if (!fail)
                    core.pendingSendConference.TryRemove(cid, out _);
            }
        }

        tox_conference_message_cb _OnConferenceMessage;
        void OnConferenceMessage(IntPtr tox, UInt32 cid, UInt32 pid, Tox_Message_Type type, string msg, UIntPtr length, IntPtr user_data)
        {
            Debug.WriteLine($"Tox: New conference message in {cid} by {pid}");
            var core = GC(user_data);
            var c = new Conference(tox, cid);
            var p = new ConferencePeer(tox, cid, pid);
            var pkey = BATS(p.publicKey);
            // You can receive your own message too. In this case, we can abuse that to easily confirm message send.
            User sender = new User(p.name, pkey, pkey, null, PresenceStatus.Online, GrabAvatar(pkey));
            if (BATS(c.peers[pid].publicKey) == core._currentUser.Identifier)
                sender = core._currentUser;
            Message message;
            if (type == Tox_Message_Type.ACTION)
                message = new ActionMessage($"{c.cid}/{pid}_{GUID()}", sender, TIME(), msg);
            else
                message = new Message($"{c.cid}/{pid}_{GUID()}", sender, TIME(), msg);
            core.UCP(_ =>
                core.RaiseMessageEvent(new MessageRecievedBottle(BATS(c.cid), message, false))
            );
        }


        tox_conference_title_cb _OnConferenceTitle;
        void OnConferenceTitle(IntPtr tox, UInt32 cid, UInt32 pid, string title, UIntPtr length, IntPtr user_data)
        {
            var core = GC(user_data);
            core.UCP(_ =>
            {
                var pkey = BATS(new Conference(tox, cid).cid);
                foreach (var conv in core.conferences)
                    if (conv.Key == cid)
                    {
                        conv.Value.DisplayName = title;
                        break;
                    }
            });
            core.SAVE();
        }

        tox_conference_peer_name_cb _OnConferencePeerName;
        void OnConferencePeerName(IntPtr tox, UInt32 cid, UInt32 pid, string name, UIntPtr length, IntPtr user_data)
        {
            var core = GC(user_data);
            core.UCP(_ =>
            {
                var pkey = BATS(new Conference(tox, cid).cid);
                foreach (var conv in core.conferences)
                    if (conv.Key == cid)
                    {
                        foreach (var p in conv.Value.Members)
                            if (p.Identifier == BATS(new Conference(tox, cid).peers[pid].publicKey))
                            {
                                p.DisplayName = name;
                                break;
                            }
                        break;
                    }
            });
            core.SAVE();
        }

        tox_conference_peer_list_changed_cb _OnConferencePeerListChanged;
        void OnConferencePeerListChanged(IntPtr tox, UInt32 cid, IntPtr user_data)
        {
            var core = GC(user_data);
            Debug.WriteLine($"Tox: Peer list for conference {cid} changed");
            core.UCP(_ =>
            {
                ConferencePeerListRefresh(GC(user_data), new Conference(tox, cid));
            });
            core.SAVE();
        }

        #endregion

        #region group chat

        // TODO: peer_name

        // TODO: peer_status

        // TODO: topic

        // TODO: name when it starts to exist

        // TODO: privacy_state

        // TODO: voice_state

        // TODO: topic_lock

        // TODO: peer_limit

        // TODO: password

        // TODO: message

        // TODO: private_message

        // TODO: custom_packet

        // TODO: custom_private_packet

        tox_group_invite_cb _OnGroupInvite;
        static void OnGroupInvite(IntPtr tox, UInt32 fid, byte[] invite_data, UIntPtr invite_data_length, string group_name, UIntPtr group_name_length, IntPtr user_data)
        {
            tox_group_invite_accept(tox, fid, invite_data, invite_data_length, "Skymuer", (UIntPtr)7, null, UIntPtr.Zero, out var err);
            Debug.WriteLine("Tox: Accepting invite: " + err);
        }

        // TODO: peer_join

        // TODO: peer_exit

        tox_group_self_join_cb _OnGroupSelfJoin;
        static void OnGroupSelfJoin(IntPtr tox, UInt32 group_number, IntPtr user_data)
        {
            Debug.WriteLine($"Tox: You joined G{group_number}");
        }

        // TODO: join_fail

        #endregion

        #region AV

        toxav_call_cb _OnCall;
        void OnCall(IntPtr av, UInt32 fid, bool audio_enabled, bool video_enabled, IntPtr user_data)
        {
            var core = GC(user_data);
            Debug.WriteLine($"Tox: Incoming call from {fid} with audio {audio_enabled}, video {video_enabled}");
            core.CALL(new CallBottle(new DirectMessage(core.friends[fid], 0, fid.ToString()), CallState.Ringing));
        }

        // TODO: call_state
        toxav_call_state_cb _OnCallState;
        void OnCallState(IntPtr av, UInt32 fid, Toxav_Friend_Call_State state, IntPtr user_data)
        {
            var core = GC(user_data);
            Debug.WriteLine($"Tox: Got call state {state} for {fid}");
            if ((state & Toxav_Friend_Call_State.ERROR) != 0)
            {
                core.ERR("Something went wrong with this call.");
                core.CompleteAvWaiter(false);
                return;
            }
            if ((state & Toxav_Friend_Call_State.FINISHED) != 0)
            {
                Debug.WriteLine($"Tox: Call with {fid} ended/declined");
                core.CSC(new CallBottle(new DirectMessage(core.friends[fid], 0, fid.ToString()), CallState.Ended));
                core.CompleteAvWaiter(false);
                return;
            }

            #region sending/accepting parsing

            core.UpdateAvCallState(state);

            #endregion

            core.CompleteAvWaiter(true);
        }

        // TODO: audio_bit_rate

        toxav_audio_receive_frame_cb _OnAudioReceiveFrame;
        void OnAudioReceiveFrame(IntPtr av, UInt32 fid, IntPtr pcmPtr, UIntPtr sample_count, byte channels, UInt32 sampling_rate, IntPtr user_data)
        {
            var core = GC(user_data);
            var expectedSize = (int)sample_count * channels;
            var pcm = new Int16[expectedSize];
            Marshal.Copy(pcmPtr, pcm, 0, expectedSize);

            core.GetAvCaller()?.HandleVoicePacket(pcm, sample_count, channels, sampling_rate);
        }

        // TODO: video_bit_rate

        toxav_video_receive_frame_cb _OnVideoReceiveFrame;
        void OnVideoReceiveFrame(IntPtr av, UInt32 fid, UInt16 width, UInt16 height, IntPtr y, IntPtr u, IntPtr v, Int32 ystride, Int32 ustride, Int32 vstride, IntPtr user_data)
        {
            Debug.WriteLine($"Tox: got video by {fid} but not handling"); // TODO. This CB might be required for call to start, I am not sure. Anyways, it should be used eventually.
        }

        #endregion
    }
}
