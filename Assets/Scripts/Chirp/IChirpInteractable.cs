namespace JourneyReverse
{
    /// <summary>
    /// 플레이어의 울음소리(Chirp) 공명 파동을 수신할 수 있는 모든 환경 오브젝트의 공통 인터페이스입니다.
    /// 천 오브젝트(ClothInteractable), 빛의 문양(LightGlyph) 등 다양한 기믹을
    /// 플레이어 코드 수정 없이 확장할 수 있도록 추상화합니다.
    /// </summary>
    public interface IChirpInteractable
    {
        /// <summary>
        /// 울음소리 파동 반경 내에 포함되었을 때 호출됩니다.
        /// </summary>
        /// <param name="power">차징 시간에 비례한 공명 강도 (0.0 ~ 1.0)</param>
        void OnChirpReceived(float power);
    }
}
