using Unity.Netcode.Components;
using UnityEngine;

namespace ClaudeScript
{
    //애니메이션 네트워크 동기화
    public class PlayerNetworkAnimator : NetworkAnimator
    {
        //기본 권한은 서버 권한
        protected override bool OnIsServerAuthoritative()
        {            
            return true;
            //return false; //Owner 권한 활성화 (오너가 지정한 애니메이션 상태가 서버 및 타 Client로 자동 동기화됨)
        }
    }
}

