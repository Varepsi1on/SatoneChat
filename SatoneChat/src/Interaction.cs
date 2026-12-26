using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using KanKikuchi.AudioManager;

namespace SatoneChat {
    public sealed partial class Panel {
        int submitFrame=-1;
        bool composingLastFrame;
        static bool EnterPressed()=>Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter);

        void SubmitFromKeyboard(){
            if(submitFrame==Time.frameCount)return;
            submitFrame=Time.frameCount;
            if(!composingLastFrame && Input.compositionString.Length==0)Send(false);
        }

        void KeyboardShortcut(){
            // Let the EventSystem finish IME handling and onEndEdit before opening anything.
            bool composing=Input.compositionString.Length!=0;
            if(Application.isFocused && EnterPressed() && !composing && !composingLastFrame &&
               !Input.GetKey(KeyCode.LeftAlt) && !Input.GetKey(KeyCode.RightAlt))
                FocusComposer();
            composingLastFrame=composing;
        }

        void FocusComposer(){
            var events=EventSystem.current;
            if(!events || events.alreadySelecting || submitFrame==Time.frameCount || busy ||
               options.gameObject.activeInHierarchy || field.isFocused || !field.interactable)return;
            var selected=events.currentSelectedGameObject;
            if(selected && selected!=field.gameObject && selected.activeInHierarchy){
                if(selected.GetComponentInParent<InputField>() ||
                   selected.GetComponentInParent<TMPro.TMP_InputField>())return;
                var button=selected.GetComponentInParent<Selectable>();
                if(button && !selected.transform.IsChildOf(transform) && button.navigation.mode!=Navigation.Mode.None)return;
            }
            if(!RoomInputAllowed())return;
            if(!panel.gameObject.activeSelf)Open(true);
            if(!chat.gameObject.activeInHierarchy)return;
            if(Calling)EndCall();
            Layer(0);
            events.SetSelectedGameObject(field.gameObject);
            field.ActivateInputField();
        }

        VoiceManager voiceBus;
        float nextBusCheck;
        bool NativeVoicePlaying(){
            if(!voiceBus && Time.realtimeSinceStartup>=nextBusCheck){
                voiceBus=UnityEngine.Object.FindObjectOfType<VoiceManager>();
                nextBusCheck=Time.realtimeSinceStartup+1f;
            }
            if(!voiceBus)return false;
            return ChannelsInUse(voiceBus.AudioPlayerList);
        }
        static bool ChannelsInUse(System.Collections.Generic.IReadOnlyList<AudioPlayer> channels){
            if(channels==null)return false;
            for(int i=0;i<channels.Count;i++){
                var player=channels[i];
                if(player==null)continue;
                if(player.CurrentState!=AudioPlayer.State.Wait)return true;
                var source=player.AudioSource;
                // Unity may report isPlaying even when an idle player has no clip.
                if(source && source.clip && source.isPlaying)return true;
            }
            return false;
        }
    }
}
