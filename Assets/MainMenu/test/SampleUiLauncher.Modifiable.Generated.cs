using UnityEngine;
            using UnityEngine.UIElements;
            using UnityEngine.InputSystem;
            using System.Collections.Generic;
            using System.Collections;
            
            public class SampleUiLauncher : MonoBehaviour
            {
                private SampleController rootControllerClass;
                private bool isMenuOpen = false;
            
                private void Awake(){
                }

                private void OnEnable()
                {
                    UIDocument rootUxml = GetComponent<UIDocument>();

                    if (rootUxml == null)
                    {
                        Debug.Log("uxml document is null / not selected  mvc generator aborted");
                            return;
                    }
                        

                    VisualElement rootVisualElement = rootUxml.rootVisualElement;
                    if (rootVisualElement == null)
                    {
                        Debug.Log("rootVisualElement is null  mvc generator aborted");
                        return;
                    }

                    // init controller and data and view of root uxml
                    
                    rootControllerClass = SampleController.GetOrCreate(rootUxml.rootVisualElement);
                }

                public void OnToggleMenu(InputAction.CallbackContext context){
                    // On ne réagit qu'à la phase "Performed" pour éviter les doublons (Started/Canceled)
                    if (!context.performed) return;
                    Debug.Log("toggleMenu called , isMenuOpen :"+isMenuOpen);

                    if(isMenuOpen){
                        rootControllerClass.Show();
                    }else{
                        rootControllerClass.Hide();
                    }
                    isMenuOpen = !isMenuOpen;
                }
            }
            