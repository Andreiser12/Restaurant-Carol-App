using System.Globalization;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.AspNetCore.Components.Rendering;

namespace RestaurantCarol.Client.Components;

// De ce exista aceste componente:
// InputText / InputTextArea / InputNumber din Blazor actualizeaza modelul pe evenimentul "change",
// adica abia cand campul pierde focusul. Scenariul cu problema:
//   1. utilizatorul apasa "Salveaza" cu un camp gol -> apare mesajul de eroare sub camp;
//   2. completeaza campul si apasa direct pe "Salveaza";
//   3. la apasarea mouse-ului campul pierde focusul -> modelul se actualizeaza -> eroarea dispare
//      -> butonul urca cu un rand -> mouse-ul se ridica in alt loc -> click-ul se pierde.
// Varianta "Live" actualizeaza modelul la fiecare tasta ("input"), deci eroarea dispare
// in timp ce utilizatorul scrie si butonul nu se mai muta in momentul click-ului.
// Mostenim componenta originala: pastram validarea, clasele CSS (valid/invalid) si
// conversiile ei; schimbam doar evenimentul din HTML-ul generat (BuildRenderTree).

public class InputTextLive : InputText
{
    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        builder.OpenElement(0, "input");
        builder.AddMultipleAttributes(1, AdditionalAttributes);
        builder.AddAttributeIfNotNullOrEmpty(2, "class", CssClass);
        builder.AddAttribute(3, "value", CurrentValueAsString);
        builder.AddAttribute(4, "oninput", EventCallback.Factory.CreateBinder<string?>(
            this, value => CurrentValueAsString = value, CurrentValueAsString));
        builder.AddElementReferenceCapture(5, element => Element = element);
        builder.CloseElement();
    }
}

public class InputTextAreaLive : InputTextArea
{
    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        builder.OpenElement(0, "textarea");
        builder.AddMultipleAttributes(1, AdditionalAttributes);
        builder.AddAttributeIfNotNullOrEmpty(2, "class", CssClass);
        builder.AddAttribute(3, "value", CurrentValueAsString);
        builder.AddAttribute(4, "oninput", EventCallback.Factory.CreateBinder<string?>(
            this, value => CurrentValueAsString = value, CurrentValueAsString));
        builder.AddElementReferenceCapture(5, element => Element = element);
        builder.CloseElement();
    }
}

public class InputNumberLive<TValue> : InputNumber<TValue>
{
    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        builder.OpenElement(0, "input");
        builder.AddAttribute(1, "step", "any");   // poate fi suprascris din pagina (ex: step="0.01")
        builder.AddMultipleAttributes(2, AdditionalAttributes);
        builder.AddAttribute(3, "type", "number");
        builder.AddAttribute(4, "inputmode", "decimal");
        builder.AddAttributeIfNotNullOrEmpty(5, "class", CssClass);
        builder.AddAttribute(6, "value", CurrentValueAsString);
        builder.AddAttribute(7, "oninput", EventCallback.Factory.CreateBinder<string?>(
            this, value => CurrentValueAsString = value, CurrentValueAsString, CultureInfo.InvariantCulture));
        builder.AddElementReferenceCapture(8, element => Element = element);
        builder.CloseElement();
    }
}

internal static class RenderTreeBuilderExtensions
{
    public static void AddAttributeIfNotNullOrEmpty(this RenderTreeBuilder builder, int sequence, string name, string? value)
    {
        if (!string.IsNullOrEmpty(value)) builder.AddAttribute(sequence, name, value);
    }
}
