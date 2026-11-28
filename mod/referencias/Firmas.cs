// Firmas mínimas de las clases del juego que usa el mod.
// Deben coincidir en nombre, tipo y clase base con las reales (NGUI y scripts del juego).
// Los cuerpos están vacíos: este ensamblado solo sirve para compilar.
using UnityEngine;

public abstract class UIRect : MonoBehaviour
{
    public abstract float alpha { get; set; }
    protected virtual void OnEnable() { }
}

public class UIWidget : UIRect
{
    public override float alpha { get => 0f; set { } }
}

public class UILabel : UIWidget
{
    public string text { get => null; set { } }
    public string processedText => null;
    protected override void OnEnable() { }
}

public class UIPanel : UIRect
{
    public override float alpha { get => 0f; set { } }
}

public abstract class UIBasicSprite : UIWidget { }
public class UISprite : UIBasicSprite { }

public class TypewriterEffect : MonoBehaviour
{
    public bool isActive => false;
}

public class InputManagerScript : MonoBehaviour
{
    public bool TappedRight;
    public bool TappedLeft;
}

public class NewTitleScreenScript : MonoBehaviour
{
    public InputManagerScript InputManager;
    public float Speed;
}

public class NewSettingsScript : MonoBehaviour
{
    public NewTitleScreenScript NewTitleScreen;
    public UIPanel[] Panel;
    public UISprite Cursor;
    public UILabel[] Labels;
    public int[] Limit;
    public int Selection;
    public int Menu;
    public bool SchoolScene;
    public bool Transition;
}
