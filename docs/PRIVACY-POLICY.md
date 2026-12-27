# Luna privacy policy

**Draft for review.** Replace every bracketed placeholder and publish this
policy at a stable public URL before Play Store submission. This draft
describes the current app behavior; review it against the release build and
applicable requirements before publication.

- **Publisher:** [LEGAL PUBLISHER NAME]
- **Contact:** [PRIVACY CONTACT EMAIL OR OTHER CONTACT METHOD]
- **Public policy URL:** [PUBLIC PRIVACY POLICY URL]
- **Last updated:** [DATE]

## Summary

Luna runs its language model on your Android device. The publisher does not
operate an account service, analytics service, advertising service, or
backend for receiving your prompts or file contents. Model files are
listed in the model catalog with Hugging Face URLs, but the current app code
does not implement model downloads or other app-initiated network requests.
A future download feature is expected to request model files from Hugging
Face. You choose the folders Luna can access through Android's folder picker.

Some extracted file text and information needed to undo file operations are
stored in Luna's app-specific storage. Android backup is enabled in the
current app configuration, so eligible app data may be included in Android
backup or device-transfer services depending on the device, Android version,
and your settings.

## Information Luna accesses and stores

When you use the app, Luna may access:

- The prompt you enter and the file or folder names and contents needed to
  carry out your task.
- Documents and folders only under locations that you select and grant
  access to through Android's Storage Access Framework (SAF).
- Information about operations Luna performs, such as paths used for
  renaming, moving, creating, or deleting files, so it can attempt to restore
  those   CHANGEs.

The app processes prompts, selected file contents, and model inference on
your device. The current code stores converted/extracted file text, restore
records, and backup copies of files marked for deletion in app-specific
storage. Downloaded model files are also stored there. These files may remain
after a task ends; the current app does not provide an in-app control to
inspect or clear all of this data. Android's app-storage controls or
uninstalling Luna can remove app-specific data, subject to Android backup
and restore behavior. Uninstalling Luna does not delete files in the folders
you selected.

Luna does not send prompts or selected file contents to the publisher or to
the model hosting service for inference. The model runs locally. If you
select a location provided by a cloud-storage app or another third-party
document provider, that provider may handle file access or transfers under
its own terms and privacy practices.

## Network access and third parties

The current app code does not implement model downloads or other
app-initiated network requests. If model downloads are added, Luna will
request model files from the Hugging Face repositories identified in the
model catalog and their hosting/CDN infrastructure. Those services will
receive connection information such as your IP address and the requested
model file, and may process it under their own privacy policies. Luna will
not send task prompts or file contents as part of model downloads.

The current app does not provide web search or other external AI/tool calls.
If a future version sends searches, prompts, or other task information to an
external provider, this policy must be updated to identify that feature,
provider, and data flow before the feature is released.

## Android permissions, notifications, and backup

Luna asks you to select folders rather than requesting unrestricted access
to shared storage. Android records the folder permissions you grant so the
app can continue to use those locations. You can revoke those grants through
Android settings.

Luna may show a notification while a task runs in the foreground. The
current Android manifest also enables app backup. Depending on Android
version, device configuration, and your backup settings, Android backup or
device-transfer services may copy eligible Luna app data. The publisher does
not operate or receive those backups; consult your Android device and backup
provider's settings and privacy information for details.

## Analytics, advertising, and data sharing

The publisher does not intend to collect personal information, and the
current app does not include developer-operated analytics, advertising, or a
service that receives task prompts or file contents. Luna does not create a
user account. Apart from the third-party services described above (model
downloads, Android platform backup, and any document provider you choose),
the app does not share task information with the publisher.

## Changes and contact

This policy will be updated if Luna's data practices or network features
change. For privacy questions, contact [PRIVACY CONTACT EMAIL OR OTHER
CONTACT METHOD].
