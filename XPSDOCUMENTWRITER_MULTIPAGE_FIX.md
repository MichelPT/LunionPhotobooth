# XpsDocumentWriter Multi-Page Fix

## The Real Problem (From Console Logs)

```
✅ Printed copy 1/3
❌ Failed to print copy 2/3: Document Writer is done writing and cannot process any more write requests.
❌ Failed to print copy 3/3: Document Writer is done writing and cannot process any more write requests.
```

## Root Cause

`XpsDocumentWriter` **closes automatically** after the first `Write()` call. You cannot call `Write()` multiple times on the same writer instance.

### What Was Wrong

```csharp
// ❌ BROKEN: Writer closes after first Write()
XpsDocumentWriter writer = PrintQueue.CreateXpsDocumentWriter(_defaultPrinter);

for (int i = 0; i < _printQuantity; i++)
{
    writer.Write(visual);  // ❌ Only works on first iteration!
}
```

## The Solution

Create a **`FixedDocument`** with multiple **`FixedPage`** objects, then write once:

```csharp
// ✅ CORRECT: Create a multi-page document
var fixedDoc = new FixedDocument();

for (int i = 0; i < _printQuantity; i++)
{
    var fixedPage = new FixedPage { Width = pageWidth, Height = pageHeight };
    var image = new Image { Source = bitmap };
    fixedPage.Children.Add(image);
    
    var pageContent = new PageContent();
    pageContent.Child = fixedPage;
    fixedDoc.Pages.Add(pageContent);
}

// ✅ Write entire document ONCE
writer.Write(fixedDoc);
```

## Why This Works

- `FixedDocument` is designed for multi-page documents
- All pages are added **before** calling `Write()`
- `XpsDocumentWriter` iterates through all pages then closes
- Result: All pages in one print job ✅

## Console Output After Fix

```
🖨️ Starting print job: 3 page(s)
  ✅ Added page 1/3 to document
  ✅ Added page 2/3 to document
  ✅ Added page 3/3 to document
🖨️ Print job completed: 3 page(s) sent as one document
```

**Result**: All requested pages now print correctly! 🎉
