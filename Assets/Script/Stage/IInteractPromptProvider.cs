using UnityEngine;

public interface IInteractPromptProvider
{
    Sprite PromptSprite { get; }
    Vector3 PromptWorldPosition { get; }
}