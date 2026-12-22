using System.Collections.Immutable;
using Autodesk.Revit.DB;
using static BimIt.Revit.Addin.GeneratedCSharpWrite.ImpactValue;

namespace BimIt.Revit.Addin.GeneratedCSharpWrite;

internal static class RevitImpactReader
{
    // A regeneration failure must follow the session's abort path. Further document reads are unsafe.
    public static bool CanRecover(Exception error) =>
        error is not (Autodesk.Revit.Exceptions.RegenerationFailedException or OutOfMemoryException);

    // Only scalar copies leave this method. No wrappers, lookup by display name, geometry or parameter enumeration.
    public static ImpactSnapshot? Read(Document document, ElementId id, ImpactBudget budget)
    {
        var element = document.GetElement(id);
        if (element is not (FamilyInstance or FamilySymbol or View or IndependentTag))
        {
            return null;
        }

        var identity = element.UniqueId;
        if (string.IsNullOrEmpty(identity) || !budget.Accept(identity))
        {
            return null;
        }

        var fields = ImmutableDictionary.CreateBuilder<ImpactField, ImpactValue>();
        var incomplete = false;

        void Field(ImpactField key, Func<ImpactValue?> get)
        {
            if (budget.Expired || fields.Count >= ImpactBudget.MaxFields)
            {
                incomplete = true;
                return;
            }

            try
            {
                var value = get();
                if (value is null || value is ImpactValue.Point { Finite: false } ||
                    value is Angle angle && !double.IsFinite(angle.Radians) ||
                    value is Text { Value: { } text } && !budget.Accept(text) ||
                    value is ImpactValue.Reference { Label: { } label } && !budget.Accept(label))
                {
                    incomplete = true;
                    return;
                }

                fields.Add(key, value);
            }
            catch (Exception error) when (CanRecover(error))
            {
                incomplete = true;
            }
        }

        ImpactValue? ParameterText(BuiltInParameter parameter)
        {
            var p = element.get_Parameter(parameter);
            return p?.StorageType == StorageType.String ? new Text(p.AsString()) : null;
        }

        ImpactValue? Referenced(ElementId target) => target == ElementId.InvalidElementId
            ? new ImpactValue.Reference(-1, null)
            : document.GetElement(target) is { } resolved ? new ImpactValue.Reference(target.Value, resolved.Name) : null;

        Field(ImpactField.Pinned, () => new Flag(element.Pinned));
        if (element is not FamilySymbol)
        {
            Field(ImpactField.Type, () => Referenced(element.GetTypeId()));
        }

        switch (element)
        {
            case FamilyInstance instance:
                Field(ImpactField.Comments, () => ParameterText(BuiltInParameter.ALL_MODEL_INSTANCE_COMMENTS));
                Field(ImpactField.Mark, () => ParameterText(BuiltInParameter.ALL_MODEL_MARK));
                Field(ImpactField.Position, () => instance.Location is LocationPoint p ? Copy(p.Point) : null);
                Field(ImpactField.Rotation, () => instance.Location is LocationPoint p ? new Angle(p.Rotation) : null);
                break;
            case FamilySymbol symbol:
                Field(ImpactField.TypeMark, () => ParameterText(BuiltInParameter.ALL_MODEL_TYPE_MARK));
                Field(ImpactField.Name, () => new Text(symbol.Name));
                break;
            case View view:
                Field(ImpactField.Name, () => new Text(view.Name));
                Field(ImpactField.Scale, () => new Number(view.Scale));
                Field(ImpactField.Template, () => Referenced(view.ViewTemplateId));
                Field(ImpactField.Detail, () => new Text(view.DetailLevel.ToString()));
                Field(ImpactField.CropActive, () => new Flag(view.CropBoxActive));
                Field(ImpactField.CropVisible, () => new Flag(view.CropBoxVisible));
                Field(ImpactField.DisplayStyle, () => new Text(view.DisplayStyle.ToString()));
                break;
            case IndependentTag tag:
                Field(ImpactField.TagText, () => new Text(tag.TagText));
                Field(ImpactField.TagHead, () => document.GetElement(tag.OwnerViewId) is View owner
                    ? new Head(owner.Id.Value, Copy(tag.TagHeadPosition), Copy(owner.RightDirection),
                        Copy(owner.UpDirection), Copy(owner.ViewDirection))
                    : null);
                Field(ImpactField.Leader, () => new Flag(tag.HasLeader));
                Field(ImpactField.Orphaned, () => new Flag(tag.IsOrphaned));
                Field(ImpactField.Orientation, () => new Text(tag.TagOrientation.ToString()));
                Field(ImpactField.Rotation, () => new Angle(tag.RotationAngle));
                break;
        }

        return new ImpactSnapshot(identity, element.GetType().Name, fields.ToImmutable(), incomplete);
    }

    private static ImpactValue.Point Copy(XYZ xyz) => new(xyz.X, xyz.Y, xyz.Z);
}
