using UnityEngine;
using UnityEngine.EventSystems;
namespace LightLimit
{
    public sealed class PulseTarget : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerClickHandler, IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        public GameRoot root; bool down,dragged,repeated;float next;Vector2 origin;
        public void OnPointerDown(PointerEventData e){if(e.button!=PointerEventData.InputButton.Left)return;down=true;dragged=repeated=false;origin=e.position;next=Time.unscaledTime+.4f;}
        public void OnPointerUp(PointerEventData e){down=false;}
        public void OnPointerClick(PointerEventData e){if(e.button==PointerEventData.InputButton.Left&&!dragged&&!repeated)root.Pulse();}
        public void OnBeginDrag(PointerEventData e){dragged=true;}
        public void OnDrag(PointerEventData e){if(Vector2.Distance(origin,e.position)>10)dragged=true;}
        public void OnEndDrag(PointerEventData e){down=false;}
        void Update(){if(down&&!dragged&&root.Session.State.settings.holdInput&&Time.unscaledTime>=next){repeated=true;root.Pulse();next=Time.unscaledTime+(float)(1/root.balance.holdPulsesPerSecond);}}
    }
}
