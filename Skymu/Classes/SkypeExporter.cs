/*==========================================================*/
// Copyright © The Skymu Team and other contributors.
// For any inquiries or concerns, email contact@skymu.app.
/*==========================================================*/
// Modification or redistribution of this code is governed
// by the terms set out in the GNU GPL 2.0 or later.
/*==========================================================*/
// License: https://www.skymu.app/licenses/gpl-2.0
// SPDX-License-Identifier: GPL-2.0-or-later
/*==========================================================*/
// Credits go to Erki Suurjaak, Skyperious, for his
// extensive documentation of the Skype SQL database format.
/*==========================================================*/
// This is an export from the native Skymu database to a Skype
// main.db (for external readers / Skyperious etc), Skymu 
// used to use a Skype-compatible main.db for its actual
// database but this was pretty bloated, unwieldy, and badly
// optimized and non maintainable as the project grew in
// scope, this is the best of both worlds and retains Skype
// reader compatibility.
/*==========================================================*/

using Avalonia.Controls;
using Avalonia.Platform.Storage;
using Microsoft.Data.Sqlite;
using Microsoft.Win32;
using Skymu.Database;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using Yggdrasil.Enumerations;
using Yggdrasil.Models;

namespace Skymu.Database
{
    public sealed class SkypeExporter
    {
        #region Fields and init
        private readonly DatabaseManager _db;
        public SkypeExporter(DatabaseManager db)
        {
            _db = db ?? throw new ArgumentNullException(nameof(db));
        }

        public async Task Export()
        {
            var options = new FilePickerSaveOptions
            {
                Title = "Export Skype database",
                SuggestedFileName = "main.db",
                DefaultExtension = "db",
                FileTypeChoices = new[]
                {
            new FilePickerFileType("Skype database")
            {
                Patterns = new[] { "main.db" }
            },
            /*new FilePickerFileType("SQLite database") // for now, let's not keep this enabled, it only confuses the user IMO
            {
                Patterns = new[] { "*.db" }
            },*/
            new FilePickerFileType("All files")
            {
                Patterns = new[] { "*.*" }
            }
        }
            };

            var file = await Skymu.Avalonia.AvaloniaHelpers.GetMainWindow().StorageProvider.SaveFilePickerAsync(options);

            if (file != null)
                ExportToPath(file.Path.LocalPath);
        }

        public void ExportToPath(string destinationPath)
        {
            if (string.IsNullOrWhiteSpace(destinationPath))
                throw new ArgumentException("No destination given.", nameof(destinationPath));

            destinationPath = Path.GetFullPath(destinationPath);

            if (string.Equals(destinationPath, Path.GetFullPath(_db.DbPath), StringComparison.OrdinalIgnoreCase))
                throw new ArgumentException("Cannot export over the live database.", nameof(destinationPath));

            string temporary = destinationPath + "." + Guid.NewGuid().ToString("N") + ".tmp";

            try
            {
                var target = new SqliteConnectionStringBuilder { DataSource = temporary, Pooling = false };

                using (var output = new SqliteConnection(target.ToString()))
                {
                    output.Open();

                    using (var transaction = output.BeginTransaction())
                    {
                        Execute(output, transaction, SkypeSchema);
                        new Writer(_db, output, transaction).Run();
                        transaction.Commit();
                    }
                }

                foreach (string suffix in new[] { "", "-wal", "-shm", "-journal" })
                {
                    string path = destinationPath + suffix;
                    if (File.Exists(path))
                        File.Delete(path);
                }

                File.Move(temporary, destinationPath);
            }
            finally
            {
                if (File.Exists(temporary))
                    File.Delete(temporary);
            }
        }

		#endregion

		#region Skype schema (shit)

		private const string SkypeSchema =
            @"
			CREATE TABLE Accounts (
				id INTEGER NOT NULL PRIMARY KEY,
				is_permanent INTEGER,
				status INTEGER,
				pwdchangestatus INTEGER,
				logoutreason INTEGER,
				commitstatus INTEGER,
				suggested_skypename TEXT,
				skypeout_balance_currency TEXT,
				skypeout_balance INTEGER,
				skypeout_precision INTEGER,
				skypein_numbers TEXT,
				subscriptions TEXT,
				cblsyncstatus INTEGER,
				contactssyncstatus INTEGER,
				offline_callforward TEXT,
				chat_policy INTEGER,
				skype_call_policy INTEGER,
				pstn_call_policy INTEGER,
				avatar_policy INTEGER,
				buddycount_policy INTEGER,
				timezone_policy INTEGER,
				webpresence_policy INTEGER,
				phonenumbers_policy INTEGER,
				voicemail_policy INTEGER,
				authrequest_policy INTEGER,
				ad_policy INTEGER,
				partner_optedout TEXT,
				service_provider_info TEXT,
				registration_timestamp INTEGER,
				nr_of_other_instances INTEGER,
				partner_channel_status TEXT,
				flamingo_xmpp_status INTEGER,
				federated_presence_policy INTEGER,
				liveid_membername TEXT,
				roaming_history_enabled INTEGER,
				cobrand_id INTEGER,
				shortcircuit_sync INTEGER,
				signin_name TEXT,
				read_receipt_optout INTEGER,
				hidden_expression_tabs TEXT,
				owner_under_legal_age INTEGER,
				type INTEGER,
				skypename TEXT,
				pstnnumber TEXT,
				fullname TEXT,
				birthday INTEGER,
				gender INTEGER,
				languages TEXT,
				country TEXT,
				province TEXT,
				city TEXT,
				phone_home TEXT,
				phone_office TEXT,
				phone_mobile TEXT,
				emails TEXT,
				homepage TEXT,
				about TEXT,
				profile_timestamp INTEGER,
				received_authrequest TEXT,
				displayname TEXT,
				refreshing INTEGER,
				given_authlevel INTEGER,
				aliases TEXT,
				authreq_timestamp INTEGER,
				mood_text TEXT,
				timezone INTEGER,
				nrof_authed_buddies INTEGER,
				ipcountry TEXT,
				given_displayname TEXT,
				availability INTEGER,
				lastonline_timestamp INTEGER,
				capabilities BLOB,
				avatar_image BLOB,
				assigned_speeddial TEXT,
				lastused_timestamp INTEGER,
				authrequest_count INTEGER,
				assigned_comment TEXT,
				alertstring TEXT,
				avatar_timestamp INTEGER,
				mood_timestamp INTEGER,
				rich_mood_text TEXT,
				synced_email BLOB,
				set_availability INTEGER,
				options_change_future BLOB,
				msa_pmn TEXT,
				authorized_time INTEGER,
				sent_authrequest TEXT,
				sent_authrequest_time INTEGER,
				sent_authrequest_serial INTEGER,
				buddyblob BLOB,
				cbl_future BLOB,
				node_capabilities INTEGER,
				node_capabilities_and INTEGER,
				revoked_auth INTEGER,
				added_in_shared_group INTEGER,
				in_shared_group INTEGER,
				authreq_history BLOB,
				profile_attachments BLOB,
				stack_version INTEGER,
				offline_authreq_id INTEGER,
				verified_email BLOB,
				verified_company BLOB,
				uses_jcs INTEGER,
				forward_starttime INTEGER
			);
			CREATE TABLE Alerts (
				id INTEGER NOT NULL PRIMARY KEY,
				is_permanent INTEGER,
				timestamp INTEGER,
				partner_name TEXT,
				is_unseen INTEGER,
				partner_id INTEGER,
				partner_event TEXT,
				partner_history TEXT,
				partner_header TEXT,
				partner_logo TEXT,
				message_content TEXT,
				message_footer TEXT,
				meta_expiry INTEGER,
				message_header_caption TEXT,
				message_header_title TEXT,
				message_header_subject TEXT,
				message_header_cancel TEXT,
				message_header_later TEXT,
				message_button_caption TEXT,
				message_button_uri TEXT,
				message_type INTEGER,
				window_size INTEGER,
				notification_id INTEGER,
				extprop_hide_from_history INTEGER,
				chatmsg_guid BLOB,
				event_flags INTEGER
			);
			CREATE TABLE AppSchemaVersion (
				ClientVersion TEXT NOT NULL,
				SQLiteSchemaVersion INTEGER NOT NULL,
				SchemaUpdateType INTEGER NOT NULL
			);
			CREATE TABLE CallHandlers (
				id INTEGER NOT NULL PRIMARY KEY,
				is_permanent INTEGER
			);
			CREATE TABLE CallMembers (
				id INTEGER NOT NULL PRIMARY KEY,
				is_permanent INTEGER,
				identity TEXT,
				dispname TEXT,
				languages TEXT,
				call_duration INTEGER,
				price_per_minute INTEGER,
				price_precision INTEGER,
				price_currency TEXT,
				payment_category TEXT,
				type INTEGER,
				status INTEGER,
				failurereason INTEGER,
				sounderror_code INTEGER,
				soundlevel INTEGER,
				pstn_statustext TEXT,
				pstn_feedback TEXT,
				forward_targets TEXT,
				forwarded_by TEXT,
				debuginfo TEXT,
				videostatus INTEGER,
				target_identity TEXT,
				mike_status INTEGER,
				is_read_only INTEGER,
				quality_status INTEGER,
				call_name TEXT,
				transfer_status INTEGER,
				transfer_active INTEGER,
				transferred_by TEXT,
				transferred_to TEXT,
				guid TEXT,
				next_redial_time INTEGER,
				nrof_redials_done INTEGER,
				nrof_redials_left INTEGER,
				transfer_topic TEXT,
				real_identity TEXT,
				start_timestamp INTEGER,
				is_conference INTEGER,
				quality_problems TEXT,
				identity_type INTEGER,
				country TEXT,
				creation_timestamp INTEGER,
				stats_xml TEXT,
				is_premium_video_sponsor INTEGER,
				is_multiparty_video_capable INTEGER,
				recovery_in_progress INTEGER,
				fallback_in_progress INTEGER,
				nonse_word TEXT,
				nr_of_delivered_push_notifications INTEGER,
				call_session_guid TEXT,
				version_string TEXT,
				ip_address TEXT,
				is_video_codec_compatible INTEGER,
				group_calling_capabilities INTEGER,
				mri_identity TEXT,
				is_seamlessly_upgraded_call INTEGER,
				voicechannel INTEGER,
				video_count_changed INTEGER,
				is_active_speaker INTEGER,
				dominant_speaker_rank INTEGER,
				participant_sponsor TEXT,
				content_sharing_role INTEGER,
				endpoint_details TEXT,
				pk_status INTEGER,
				call_db_id INTEGER,
				prime_status INTEGER,
				light_weight_meeting_role INTEGER,
				capabilities INTEGER,
				endpoint_type INTEGER,
				accepted_by TEXT,
				is_server_muted INTEGER,
				admit_failure_reason INTEGER
			);
			CREATE TABLE Calls (
				id INTEGER NOT NULL PRIMARY KEY,
				is_permanent INTEGER,
				begin_timestamp INTEGER,
				topic TEXT,
				is_muted INTEGER,
				is_unseen_missed INTEGER,
				host_identity TEXT,
				is_hostless INTEGER,
				mike_status INTEGER,
				duration INTEGER,
				soundlevel INTEGER,
				access_token TEXT,
				active_members INTEGER,
				is_active INTEGER,
				name TEXT,
				video_disabled INTEGER,
				joined_existing INTEGER,
				server_identity TEXT,
				vaa_input_status INTEGER,
				is_incoming INTEGER,
				is_conference INTEGER,
				is_on_hold INTEGER,
				start_timestamp INTEGER,
				quality_problems TEXT,
				current_video_audience TEXT,
				premium_video_status INTEGER,
				premium_video_is_grace_period INTEGER,
				is_premium_video_sponsor INTEGER,
				premium_video_sponsor_list TEXT,
				technology INTEGER,
				max_videoconfcall_participants INTEGER,
				optimal_remote_videos_in_conference INTEGER,
				message_id TEXT,
				status INTEGER,
				thread_id TEXT,
				leg_id TEXT,
				conversation_type TEXT,
				datachannel_object_id INTEGER,
				endpoint_details TEXT,
				caller_mri_identity TEXT,
				member_count_changed INTEGER,
				transfer_status INTEGER,
				transfer_failure_reason INTEGER,
				old_members BLOB,
				partner_handle TEXT,
				partner_dispname TEXT,
				type INTEGER,
				failurereason INTEGER,
				failurecode INTEGER,
				pstn_number TEXT,
				old_duration INTEGER,
				conf_participants BLOB,
				pstn_status TEXT,
				members BLOB,
				conv_dbid INTEGER,
				is_server_muted INTEGER,
				forwarding_destination_type TEXT,
				incoming_type TEXT,
				onbehalfof_mri TEXT,
				transferor_mri TEXT,
				light_weight_meeting_count_changed INTEGER
			);
			CREATE TABLE ChatMembers (
				id INTEGER NOT NULL PRIMARY KEY,
				is_permanent INTEGER,
				chatname TEXT,
				identity TEXT,
				role INTEGER,
				is_active INTEGER,
				cur_activities INTEGER,
				adder TEXT
			);
			CREATE TABLE Chats (
				id INTEGER NOT NULL PRIMARY KEY,
				is_permanent INTEGER,
				name TEXT,
				timestamp INTEGER,
				adder TEXT,
				type INTEGER,
				posters TEXT,
				participants TEXT,
				topic TEXT,
				activemembers TEXT,
				friendlyname TEXT,
				alertstring TEXT,
				is_bookmarked INTEGER,
				activity_timestamp INTEGER,
				mystatus INTEGER,
				passwordhint TEXT,
				description TEXT,
				options INTEGER,
				picture BLOB,
				guidelines TEXT,
				dialog_partner TEXT,
				myrole INTEGER,
				applicants TEXT,
				banned_users TEXT,
				topic_xml TEXT,
				name_text TEXT,
				unconsumed_suppressed_msg INTEGER,
				unconsumed_normal_msg INTEGER,
				unconsumed_elevated_msg INTEGER,
				unconsumed_msg_voice INTEGER,
				state_data BLOB,
				lifesigns INTEGER,
				last_change INTEGER,
				first_unread_message INTEGER,
				pk_type INTEGER,
				dbpath TEXT,
				split_friendlyname TEXT,
				conv_dbid INTEGER
			);
			CREATE TABLE ContactGroups (
				id INTEGER NOT NULL PRIMARY KEY,
				is_permanent INTEGER,
				type_old INTEGER,
				given_displayname TEXT,
				nrofcontacts INTEGER,
				nrofcontacts_online INTEGER,
				custom_group_id INTEGER,
				type INTEGER,
				associated_chat TEXT,
				proposer TEXT,
				description TEXT,
				members TEXT,
				cbl_id INTEGER,
				cbl_blob BLOB,
				fixed INTEGER,
				keep_sharedgroup_contacts INTEGER,
				chats TEXT,
				extprop_is_hidden INTEGER,
				extprop_sortorder_value INTEGER,
				extprop_is_expanded INTEGER,
				given_sortorder INTEGER,
				abch_guid TEXT
			);
			CREATE TABLE Contacts (
				id INTEGER NOT NULL PRIMARY KEY,
				is_permanent INTEGER,
				type INTEGER,
				skypename TEXT,
				pstnnumber TEXT,
				aliases TEXT,
				fullname TEXT,
				birthday INTEGER,
				gender INTEGER,
				languages TEXT,
				country TEXT,
				province TEXT,
				city TEXT,
				phone_home TEXT,
				phone_office TEXT,
				phone_mobile TEXT,
				emails TEXT,
				hashed_emails TEXT,
				homepage TEXT,
				about TEXT,
				avatar_image BLOB,
				mood_text TEXT,
				rich_mood_text TEXT,
				timezone INTEGER,
				capabilities BLOB,
				profile_timestamp INTEGER,
				nrof_authed_buddies INTEGER,
				ipcountry TEXT,
				avatar_timestamp INTEGER,
				mood_timestamp INTEGER,
				received_authrequest TEXT,
				authreq_timestamp INTEGER,
				lastonline_timestamp INTEGER,
				availability INTEGER,
				displayname TEXT,
				refreshing INTEGER,
				given_authlevel INTEGER,
				given_displayname TEXT,
				assigned_speeddial TEXT,
				assigned_comment TEXT,
				alertstring TEXT,
				lastused_timestamp INTEGER,
				authrequest_count INTEGER,
				assigned_phone1 TEXT,
				assigned_phone1_label TEXT,
				assigned_phone2 TEXT,
				assigned_phone2_label TEXT,
				assigned_phone3 TEXT,
				assigned_phone3_label TEXT,
				buddystatus INTEGER,
				isauthorized INTEGER,
				popularity_ord INTEGER,
				external_id TEXT,
				external_system_id TEXT,
				isblocked INTEGER,
				authorization_certificate BLOB,
				certificate_send_count INTEGER,
				account_modification_serial_nr INTEGER,
				saved_directory_blob BLOB,
				nr_of_buddies INTEGER,
				server_synced INTEGER,
				contactlist_track INTEGER,
				last_used_networktime INTEGER,
				authorized_time INTEGER,
				sent_authrequest TEXT,
				sent_authrequest_time INTEGER,
				sent_authrequest_serial INTEGER,
				buddyblob BLOB,
				cbl_future BLOB,
				node_capabilities INTEGER,
				revoked_auth INTEGER,
				added_in_shared_group INTEGER,
				in_shared_group INTEGER,
				authreq_history BLOB,
				profile_attachments BLOB,
				stack_version INTEGER,
				offline_authreq_id INTEGER,
				node_capabilities_and INTEGER,
				authreq_crc INTEGER,
				authreq_src INTEGER,
				pop_score INTEGER,
				authreq_nodeinfo BLOB,
				main_phone TEXT,
				unified_servants TEXT,
				phone_home_normalized TEXT,
				phone_office_normalized TEXT,
				phone_mobile_normalized TEXT,
				sent_authrequest_initmethod INTEGER,
				authreq_initmethod INTEGER,
				verified_email BLOB,
				verified_company BLOB,
				sent_authrequest_extrasbitmask INTEGER,
				liveid_cid TEXT,
				extprop_seen_birthday INTEGER,
				extprop_sms_target INTEGER,
				extprop_external_data TEXT,
				is_auto_buddy INTEGER,
				group_membership INTEGER,
				is_mobile INTEGER,
				is_trusted INTEGER,
				avatar_url TEXT,
				firstname TEXT,
				lastname TEXT,
				network_availability INTEGER,
				avatar_url_new TEXT,
				avatar_hiresurl TEXT,
				avatar_hiresurl_new TEXT,
				profile_json TEXT,
				profile_etag TEXT,
				dirblob_last_search_time INTEGER,
				mutual_friend_count INTEGER
			);
			CREATE TABLE ContentSharings (
				id INTEGER NOT NULL PRIMARY KEY,
				is_permanent INTEGER,
				call_id INTEGER,
				identity TEXT,
				status INTEGER,
				sharing_id TEXT,
				state TEXT,
				failurereason INTEGER,
				failurecode INTEGER,
				failuresubcode INTEGER
			);
			CREATE TABLE ConversationViews (
				id INTEGER NOT NULL PRIMARY KEY,
				is_permanent INTEGER,
				view_id INTEGER
			);
			CREATE TABLE Conversations (
				id INTEGER NOT NULL PRIMARY KEY,
				is_permanent INTEGER,
				identity TEXT,
				type INTEGER,
				live_host TEXT,
				live_is_hostless INTEGER,
				live_call_technology INTEGER,
				optimal_remote_videos_in_conference INTEGER,
				live_start_timestamp INTEGER,
				live_is_muted INTEGER,
				max_videoconfcall_participants INTEGER,
				alert_string TEXT,
				is_bookmarked INTEGER,
				is_blocked INTEGER,
				given_displayname TEXT,
				displayname TEXT,
				local_livestatus INTEGER,
				inbox_timestamp INTEGER,
				inbox_message_id INTEGER,
				last_message_id INTEGER,
				unconsumed_suppressed_messages INTEGER,
				unconsumed_normal_messages INTEGER,
				unconsumed_elevated_messages INTEGER,
				unconsumed_messages_voice INTEGER,
				active_vm_id INTEGER,
				context_horizon INTEGER,
				consumption_horizon INTEGER,
				consumption_horizon__ms INTEGER,
				last_activity_timestamp INTEGER,
				active_invoice_message INTEGER,
				spawned_from_convo_id INTEGER,
				pinned_order INTEGER,
				creator TEXT,
				creation_timestamp INTEGER,
				my_status INTEGER,
				opt_joining_enabled INTEGER,
				opt_moderated INTEGER,
				opt_access_token TEXT,
				opt_entry_level_rank INTEGER,
				opt_disclose_history INTEGER,
				opt_history_limit_in_days INTEGER,
				opt_admin_only_activities INTEGER,
				passwordhint TEXT,
				meta_name TEXT,
				meta_topic TEXT,
				meta_guidelines TEXT,
				meta_picture BLOB,
				picture TEXT,
				is_p2p_migrated INTEGER,
				migration_instructions_posted INTEGER,
				premium_video_status INTEGER,
				premium_video_is_grace_period INTEGER,
				guid TEXT,
				dialog_partner TEXT,
				meta_description TEXT,
				premium_video_sponsor_list TEXT,
				mcr_caller TEXT,
				chat_dbid INTEGER,
				history_horizon INTEGER,
				history_sync_state TEXT,
				thread_version TEXT,
				consumption_horizon_set_at INTEGER,
				alt_identity TEXT,
				in_migrated_thread_since INTEGER,
				awareness_liveState TEXT,
				join_url TEXT,
				reaction_thread TEXT,
				parent_thread TEXT,
				consumption_horizon_rid INTEGER,
				consumption_horizon_crc INTEGER,
				consumption_horizon_bookmark INTEGER,
				client_id TEXT,
				last_synced_message_id INTEGER,
				last_synced_message_version INTEGER,
				last_synced_days INTEGER,
				version INTEGER,
				endpoint_details TEXT,
				extprop_profile_height INTEGER,
				extprop_chat_width INTEGER,
				extprop_chat_left_margin INTEGER,
				extprop_chat_right_margin INTEGER,
				extprop_entry_height INTEGER,
				extprop_windowpos_x INTEGER,
				extprop_windowpos_y INTEGER,
				extprop_windowpos_w INTEGER,
				extprop_windowpos_h INTEGER,
				extprop_window_maximized INTEGER,
				extprop_window_detached INTEGER,
				extprop_pinned_order INTEGER,
				extprop_new_in_inbox INTEGER,
				extprop_tab_order INTEGER,
				extprop_video_layout INTEGER,
				extprop_video_chat_height INTEGER,
				extprop_chat_avatar INTEGER,
				extprop_consumption_timestamp INTEGER,
				extprop_form_visible INTEGER,
				extprop_recovery_mode INTEGER,
				extprop_translator_enabled INTEGER,
				extprop_translator_call_my_lang TEXT,
				extprop_translator_call_other_lang TEXT,
				extprop_translator_chat_my_lang TEXT,
				extprop_translator_chat_other_lang TEXT,
				extprop_conversation_first_unread_emote INTEGER,
				datachannel_object_id INTEGER,
				invite_status INTEGER,
				highlights_follow_pending TEXT,
				highlights_follow_waiting TEXT,
				highlights_add_pending TEXT,
				highlights_add_waiting TEXT
			);
			CREATE TABLE DataChannels (
				id INTEGER NOT NULL PRIMARY KEY,
				is_permanent INTEGER,
				status INTEGER
			);
			CREATE TABLE DbMeta (
				key TEXT NOT NULL PRIMARY KEY,
				value TEXT
			);
			CREATE TABLE LegacyMessages (
				id INTEGER NOT NULL PRIMARY KEY,
				is_permanent INTEGER
			);
			CREATE TABLE LightWeightMeetings (
				id INTEGER NOT NULL PRIMARY KEY,
				is_permanent INTEGER,
				call_id INTEGER,
				status INTEGER,
				state TEXT,
				failurereason INTEGER,
				failurecode INTEGER,
				failuresubcode INTEGER
			);
			CREATE TABLE MediaDocuments (
				id INTEGER NOT NULL PRIMARY KEY,
				is_permanent INTEGER,
				storage_document_id INTEGER,
				status INTEGER,
				doc_type INTEGER,
				uri TEXT,
				original_name TEXT,
				title TEXT,
				description TEXT,
				thumbnail_url TEXT,
				web_url TEXT,
				mime_type TEXT,
				type TEXT,
				service TEXT,
				consumption_status INTEGER,
				convo_id INTEGER,
				message_id INTEGER,
				sending_status INTEGER,
				ams_id TEXT
			);
			CREATE TABLE MessageAnnotations (
				id INTEGER NOT NULL PRIMARY KEY,
				is_permanent INTEGER,
				message_id INTEGER,
				type INTEGER,
				key TEXT,
				value TEXT,
				author TEXT,
				timestamp INTEGER,
				status INTEGER
			);
			CREATE TABLE Messages (
				id INTEGER NOT NULL PRIMARY KEY,
				is_permanent INTEGER,
				chatname TEXT,
				timestamp INTEGER,
				author TEXT,
				from_dispname TEXT,
				chatmsg_type INTEGER,
				identities TEXT,
				leavereason INTEGER,
				body_xml TEXT,
				chatmsg_status INTEGER,
				body_is_rawxml INTEGER,
				edited_by TEXT,
				edited_timestamp INTEGER,
				newoptions INTEGER,
				newrole INTEGER,
				dialog_partner TEXT,
				oldoptions INTEGER,
				guid BLOB,
				convo_id INTEGER,
				type INTEGER,
				sending_status INTEGER,
				param_key INTEGER,
				param_value INTEGER,
				reason TEXT,
				error_code INTEGER,
				consumption_status INTEGER,
				author_was_live INTEGER,
				participant_count INTEGER,
				pk_id INTEGER,
				crc INTEGER,
				remote_id INTEGER,
				call_guid TEXT,
				extprop_contact_review_date TEXT,
				extprop_contact_received_stamp INTEGER,
				extprop_contact_reviewed INTEGER,
				option_bits INTEGER,
				server_id INTEGER,
				annotation_version INTEGER,
				timestamp__ms INTEGER,
				language TEXT,
				bots_settings TEXT,
				reaction_thread TEXT,
				content_flags INTEGER
			);
			CREATE TABLE Participants (
				id INTEGER NOT NULL PRIMARY KEY,
				is_permanent INTEGER,
				convo_id INTEGER,
				identity TEXT,
				rank INTEGER,
				requested_rank INTEGER,
				text_status INTEGER,
				voice_status INTEGER,
				live_identity TEXT,
				live_price_for_me TEXT,
				live_fwd_identities TEXT,
				live_start_timestamp INTEGER,
				sound_level INTEGER,
				debuginfo TEXT,
				next_redial_time INTEGER,
				nrof_redials_left INTEGER,
				last_voice_error TEXT,
				quality_problems TEXT,
				live_type INTEGER,
				live_country TEXT,
				transferred_by TEXT,
				transferred_to TEXT,
				adder TEXT,
				sponsor TEXT,
				last_leavereason INTEGER,
				is_premium_video_sponsor INTEGER,
				is_multiparty_video_capable INTEGER,
				live_identity_to_use TEXT,
				livesession_recovery_in_progress INTEGER,
				livesession_fallback_in_progress INTEGER,
				is_multiparty_video_updatable INTEGER,
				live_ip_address TEXT,
				is_video_codec_compatible INTEGER,
				group_calling_capabilities INTEGER,
				is_seamlessly_upgraded_call INTEGER,
				live_voicechannel INTEGER,
				read_horizon INTEGER,
				is_active_speaker INTEGER,
				dominant_speaker_rank INTEGER,
				endpoint_details TEXT,
				messaging_mode INTEGER,
				real_identity TEXT,
				adding_in_progress_since INTEGER
			);
			CREATE TABLE SMSes (
				id INTEGER NOT NULL PRIMARY KEY,
				is_permanent INTEGER,
				is_failed_unseen INTEGER,
				price_precision INTEGER,
				type INTEGER,
				status INTEGER,
				failurereason INTEGER,
				price INTEGER,
				price_currency TEXT,
				target_numbers TEXT,
				target_statuses BLOB,
				body TEXT,
				timestamp INTEGER,
				reply_to_number TEXT,
				chatmsg_id INTEGER,
				extprop_hide_from_history INTEGER,
				extprop_extended INTEGER,
				identity TEXT,
				notification_id INTEGER,
				event_flags INTEGER,
				reply_id_number TEXT,
				convo_name TEXT,
				outgoing_reply_type INTEGER,
				error_category INTEGER
			);
			CREATE TABLE Transfers (
				id INTEGER NOT NULL PRIMARY KEY,
				is_permanent INTEGER,
				type INTEGER,
				partner_handle TEXT,
				partner_dispname TEXT,
				status INTEGER,
				failurereason INTEGER,
				starttime INTEGER,
				finishtime INTEGER,
				filepath TEXT,
				filename TEXT,
				filesize TEXT,
				bytestransferred TEXT,
				bytespersecond INTEGER,
				chatmsg_guid BLOB,
				chatmsg_index INTEGER,
				convo_id INTEGER,
				pk_id INTEGER,
				nodeid BLOB,
				last_activity INTEGER,
				flags INTEGER,
				old_status INTEGER,
				old_filepath INTEGER,
				extprop_localfilename TEXT,
				extprop_hide_from_history INTEGER,
				extprop_window_visible INTEGER,
				extprop_handled_by_chat INTEGER,
				accepttime INTEGER,
				parent_id INTEGER,
				offer_send_list TEXT
			);
			CREATE TABLE Translators (
				id INTEGER NOT NULL PRIMARY KEY,
				is_permanent INTEGER
			);
			CREATE TABLE VideoMessages (
				id INTEGER NOT NULL PRIMARY KEY,
				is_permanent INTEGER,
				qik_id BLOB,
				attached_msg_ids TEXT,
				sharing_id TEXT,
				status INTEGER,
				vod_status INTEGER,
				vod_path TEXT,
				local_path TEXT,
				public_link TEXT,
				progress INTEGER,
				title TEXT,
				description TEXT,
				author TEXT,
				creation_timestamp INTEGER,
				type TEXT
			);
			CREATE TABLE Videos (
				id INTEGER NOT NULL PRIMARY KEY,
				is_permanent INTEGER,
				status INTEGER,
				dimensions TEXT,
				error TEXT,
				debuginfo TEXT,
				duration_1080 INTEGER,
				duration_720 INTEGER,
				duration_hqv INTEGER,
				duration_vgad2 INTEGER,
				duration_ltvgad2 INTEGER,
				timestamp INTEGER,
				hq_present INTEGER,
				duration_ss INTEGER,
				ss_timestamp INTEGER,
				media_type INTEGER,
				convo_id INTEGER,
				device_path TEXT,
				device_name TEXT,
				participant_id INTEGER,
				rank INTEGER
			);
			CREATE TABLE Voicemails (
				id INTEGER NOT NULL PRIMARY KEY,
				is_permanent INTEGER,
				type INTEGER,
				partner_handle TEXT,
				partner_dispname TEXT,
				status INTEGER,
				failurereason INTEGER,
				subject TEXT,
				timestamp INTEGER,
				duration INTEGER,
				allowed_duration INTEGER,
				playback_progress INTEGER,
				convo_id INTEGER,
				chatmsg_guid BLOB,
				notification_id INTEGER,
				flags INTEGER,
				size INTEGER,
				path TEXT,
				failures INTEGER,
				vflags INTEGER,
				xmsg TEXT,
				extprop_hide_from_history INTEGER
			);";

        #endregion

        #region Database writer

        private sealed class Writer
        {
            private readonly DatabaseManager _db;
            private readonly User _me;
            private readonly SqliteConnection _output;
            private readonly SqliteTransaction _transaction;
            private long _nextMessageId = 1;

            public Writer(DatabaseManager db, SqliteConnection output, SqliteTransaction transaction)
            {
                _db = db;
                _me = db.Accounts.Read()
                    ?? throw new InvalidOperationException("No local account found in the database.");
                _output = output;
                _transaction = transaction;
            }

            public void Run()
            {
                WriteAccountAndContacts();
                WriteConversations();
            }

			// You may ask why does SkypeName not prefer the Username? Surely that would
			// look more accurate to Skype and convey some more useful info?
			// This would be pretty cool if usernames were immutable, however, they're not
			// and unfortunately only identifiers are a surefire way to mark a unique user,
			// so the SkypeName will always be a random string at least on Discord.
            private static string SkypeName(string id) =>
                string.IsNullOrEmpty(id) || !char.IsDigit(id[0]) ? id : "id-" + id;

            private static string Escape(string text) => SecurityElement.Escape(text ?? string.Empty);

            private byte[] AvatarOf(AvatarKind kind, string id)
            {
                var record = _db.Avatars.Read(kind, id);
                if (record?.Image == null || record.Image.Length == 0)
                    return null;
                return new byte[] { 0 }.Concat(record.Image).ToArray();
            }

            private long Insert(string table, params (string Column, object Value)[] values)
            {
                string columns = string.Join(", ", values.Select(v => v.Column));
                string names = string.Join(", ", values.Select(v => "@" + v.Column));

                using var cmd = _output.CreateCommand();
                cmd.Transaction = _transaction;
                cmd.CommandText = $"INSERT INTO {table} ({columns}) VALUES ({names}) RETURNING rowid;";
                foreach (var (col, val) in values)
                    cmd.Parameters.AddWithValue("@" + col, val ?? DBNull.Value);

                return Convert.ToInt64(cmd.ExecuteScalar());
            }

            private void WriteAccountAndContacts()
            {
                Insert(
                    "Accounts",
                    ("is_permanent", 1),
                    ("skypename", SkypeName(_me.Identifier)),
                    ("fullname", _me.DisplayName),
                    ("displayname", _me.DisplayName),
                    ("mood_text", _me.Status),
                    ("avatar_image", AvatarOf(AvatarKind.User, _me.Identifier))
                );

                foreach (User contact in _db.Contacts.Read())
                {
                    Insert(
                        "Contacts",
                        ("is_permanent", 1),
                        ("type", 1),
                        ("skypename", SkypeName(contact.Identifier)),
                        ("fullname", contact.DisplayName),
                        ("displayname", contact.DisplayName),
                        ("mood_text", contact.Status),
                        ("avatar_image", AvatarOf(AvatarKind.User, contact.Identifier)),
                        ("isauthorized", 1),
                        ("isblocked", 0),
                        ("buddystatus", 3)
                    );
                }
            }

            private void WriteConversations()
            {
                foreach (Conversation conversation in _db.Conversations.Read())
                {
                    bool direct = conversation is DirectMessage;
                    string partnerId = direct ? ((DirectMessage)conversation).Partner?.Identifier : null;
                    string identity = SkypeName(direct ? partnerId ?? conversation.Identifier : conversation.Identifier);

                    long lastActivity = conversation.LastMessageTime == DateTime.MinValue
                        ? 0
                        : new DateTimeOffset(conversation.LastMessageTime).ToUnixTimeSeconds();

                    long convoId = Insert(
                        "Conversations",
                        ("is_permanent", 1),
                        ("identity", identity),
                        ("type", direct ? 1 : 2),
                        ("displayname", direct ? (conversation as DirectMessage)?.Partner?.DisplayName ?? identity : conversation.DisplayName),
                        ("meta_topic", direct ? null : conversation.DisplayName),
                        ("meta_picture", direct ? null : AvatarOf(AvatarKind.Group, conversation.Identifier)),
                        ("dialog_partner", direct ? identity : null),
                        ("last_activity_timestamp", lastActivity),
                        ("unconsumed_normal_messages", conversation.UnreadCount),
                        ("my_status", 0)
                    );

                    var members = new HashSet<string>(StringComparer.Ordinal);
                    if (direct && partnerId != null)
                        members.Add(partnerId);
                    else if (conversation is Group group && group.Members != null)
                        foreach (var m in group.Members)
                            if (!string.IsNullOrEmpty(m?.Identifier))
                                members.Add(m.Identifier);

                    members.Add(_me.Identifier);

                    foreach (string member in members)
                        Insert("Participants", ("is_permanent", 1), ("convo_id", convoId), ("identity", SkypeName(member)));

                    string chatName = direct
                        ? $"#{SkypeName(_me.Identifier)}/${identity}"
                        : identity;

                    long lastMessageId = WriteMessages(conversation, convoId, chatName, direct ? identity : null);

                    if (lastMessageId != 0)
                    {
                        using var cmd = _output.CreateCommand();
                        cmd.Transaction = _transaction;
                        cmd.CommandText =
                            @"UPDATE Conversations 
							  SET last_message_id = @message,
							      creation_timestamp = (SELECT MIN(timestamp) FROM Messages WHERE convo_id = @convo)
							  WHERE id = @convo;";
                        cmd.Parameters.AddWithValue("@message", lastMessageId);
                        cmd.Parameters.AddWithValue("@convo", convoId);
                        cmd.ExecuteNonQuery();
                    }
                }
            }

            private long WriteMessages(Conversation conversation, long convoId, string chatName, string dialogPartner)
            {
                var items = _db.Messages.Read(conversation);
                long last = 0;

                var byId = new Dictionary<string, Message>(StringComparer.Ordinal);
                foreach (var item in items.OfType<Message>())
                    if (!string.IsNullOrEmpty(item.Identifier))
                        byId[item.Identifier] = item;

                foreach (ConversationItem item in items)
                {
                    if (item is CallStartedNotice started)
                    {
                        last = AddCallMessage(started, convoId, chatName, dialogPartner, ended: false);
                        continue;
                    }

                    if (item is CallEndedNotice ended)
                    {
                        last = AddCallMessage(ended, convoId, chatName, dialogPartner, ended: true, duration: ended.Duration);
                        continue;
                    }

                    if (item is Message message)
                    {
                        last = AddTextOrFileMessage(message, convoId, chatName, dialogPartner, byId);
                    }
                }

                return last;
            }

            private long AddCallMessage(
                ConversationItem notice,
                long convoId,
                string chatName,
                string dialogPartner,
                bool ended,
                TimeSpan? duration = null)
            {
                User author = notice is CallStartedNotice s ? s.StartedBy :
                              notice is CallEndedNotice e ? e.StartedBy : null;

                string authorId = SkypeName(author?.Identifier);
                string name = author?.DisplayName ?? authorId;

                string durationXml = ended && duration.HasValue
                    ? $"<duration>{duration.Value.TotalSeconds.ToString(CultureInfo.InvariantCulture)}</duration>"
                    : string.Empty;

                string body =
                    $"<partlist type=\"{(ended ? "ended" : "started")}\" alt=\"\">" +
                    $"<part identity=\"{Escape(authorId)}\"><name>{Escape(name)}</name>{durationXml}</part></partlist>";

                long ts = new DateTimeOffset(notice.Time).ToUnixTimeSeconds();
                long tsMs = new DateTimeOffset(notice.Time).ToUnixTimeMilliseconds();

                long id = _nextMessageId++;
                Insert(
                    "Messages",
                    ("id", id),
                    ("is_permanent", 1),
                    ("convo_id", convoId),
                    ("chatname", chatName),
                    ("dialog_partner", dialogPartner),
                    ("author", authorId),
                    ("from_dispname", name),
                    ("timestamp", ts),
                    ("timestamp__ms", tsMs),
                    ("type", ended ? 39 : 30),
                    ("chatmsg_type", 18),
                    ("chatmsg_status", 4),
                    ("sending_status", 2),
                    ("body_is_rawxml", 0),
                    ("body_xml", body),
                    ("guid", MakeGuid(chatName, id, "call")),
                    ("pk_id", id),
                    ("remote_id", id)
                );
                return id;
            }

            private long AddTextOrFileMessage(
                Message message,
                long convoId,
                string chatName,
                string dialogPartner,
                Dictionary<string, Message> byId)
            {
                string authorId = SkypeName(message.Author?.Identifier);
                string name = message.Author?.DisplayName ?? authorId;
                long ts = new DateTimeOffset(message.Time).ToUnixTimeSeconds();
                long tsMs = new DateTimeOffset(message.Time).ToUnixTimeMilliseconds();

                bool hasFiles = message.Attachments != null && message.Attachments.Length > 0;
                bool hasText = !string.IsNullOrEmpty(message.Text) || !hasFiles;

                long last = 0;

                if (hasText)
                {
                    string body = Escape(message.Text);

                    if (message.ParentMessage != null && byId.TryGetValue(message.ParentMessage.Identifier ?? "", out var parent))
                    {
                        string parentName = parent.Author?.DisplayName ?? SkypeName(parent.Author?.Identifier);
                        body =
                            $"<quote author=\"{Escape(SkypeName(parent.Author?.Identifier))}\" " +
                            $"authorname=\"{Escape(parentName)}\" " +
                            $"timestamp=\"{new DateTimeOffset(parent.Time).ToUnixTimeSeconds()}\">" +
                            $"<legacyquote>{Escape(parentName)}: </legacyquote>" +
                            $"{Escape(parent.Text)}" +
                            $"<legacyquote>\n\n&lt;&lt;&lt; </legacyquote></quote>{body}";
                    }

                    bool isAction = message is ActionMessage;
                    long id = _nextMessageId++;
                    Insert(
                        "Messages",
                        ("id", id),
                        ("is_permanent", 1),
                        ("convo_id", convoId),
                        ("chatname", chatName),
                        ("dialog_partner", dialogPartner),
                        ("author", authorId),
                        ("from_dispname", name),
                        ("timestamp", ts),
                        ("timestamp__ms", tsMs),
                        ("type", isAction ? 60 : 61),
                        ("chatmsg_type", isAction ? 2 : 3),
                        ("chatmsg_status", message.Author?.Identifier == _me.Identifier ? 2 : 4),
                        ("sending_status", 2),
                        ("body_is_rawxml", 0),
                        ("body_xml", body),
                        ("guid", MakeGuid(chatName, id, "text")),
                        ("pk_id", id),
                        ("remote_id", id)
                    );
                    last = id;
                }

                if (hasFiles)
                {
                    byte[] guid = MakeGuid(chatName, _nextMessageId, "files");
                    var files = message.Attachments;

                    string list = string.Concat(
                        files.Select((f, i) =>
                            $"<file index=\"{i}\" size=\"{f.Size}\">{Escape(f.Name)}</file>"));

                    long id = _nextMessageId++;
                    Insert(
                        "Messages",
                        ("id", id),
                        ("is_permanent", 1),
                        ("convo_id", convoId),
                        ("chatname", chatName),
                        ("dialog_partner", dialogPartner),
                        ("author", authorId),
                        ("from_dispname", name),
                        ("timestamp", ts),
                        ("timestamp__ms", tsMs),
                        ("type", 68),
                        ("chatmsg_type", 7),
                        ("chatmsg_status", message.Author?.Identifier == _me.Identifier ? 2 : 4),
                        ("sending_status", 2),
                        ("body_is_rawxml", 0),
                        ("body_xml", $"<files alt=\"\">{list}</files>"),
                        ("guid", guid),
                        ("pk_id", id),
                        ("remote_id", id)
                    );
                    last = id;

                    bool outgoing = message.Author?.Identifier == _me.Identifier;
                    string partner = dialogPartner ?? authorId;

                    for (int i = 0; i < files.Length; i++)
                    {
                        var f = files[i];
                        Insert(
                            "Transfers",
                            ("is_permanent", 1),
                            ("type", outgoing ? 2 : 1),
                            ("partner_handle", partner),
                            ("partner_dispname", outgoing ? null : name),
                            ("status", string.IsNullOrEmpty(f.FilePath) ? 1 : 8),
                            ("starttime", ts),
                            ("finishtime", string.IsNullOrEmpty(f.FilePath) ? 0 : ts),
                            ("filepath", f.FilePath ?? string.Empty),
                            ("filename", f.Name),
                            ("filesize", f.Size.ToString(CultureInfo.InvariantCulture)),
                            ("bytestransferred", (string.IsNullOrEmpty(f.FilePath) ? 0 : f.Size).ToString(CultureInfo.InvariantCulture)),
                            ("convo_id", convoId),
                            ("chatmsg_guid", guid),
                            ("chatmsg_index", i)
                        );
                    }
                }

                return last;
            }

            private static byte[] MakeGuid(string conversationId, long seq, string suffix)
            {
                using var sha = SHA256.Create();
                return sha.ComputeHash(Encoding.UTF8.GetBytes($"{conversationId}\n{seq}\n{suffix}"));
            }
        }

        private static void Execute(SqliteConnection connection, SqliteTransaction transaction, string sql)
        {
            using var cmd = connection.CreateCommand();
            cmd.Transaction = transaction;
            cmd.CommandText = sql;
            cmd.ExecuteNonQuery();
        }

		#endregion
	}
}