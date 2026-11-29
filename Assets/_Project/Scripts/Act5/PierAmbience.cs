using System.Collections;
using UnityEngine;

namespace TheDelivery.Act5
{
    public sealed class PierAmbience : MonoBehaviour
    {
        [SerializeField] private Light workLight;
        [SerializeField] private AudioSource hull, water;
        [SerializeField] private AudioClip[] wash;

        private IEnumerator Start()
        {
            float level = workLight.intensity;
            float nextCreak = Time.time + 8f;
            while (true)
            {
                water.pitch = Random.Range(.65f, .86f);
                water.PlayOneShot(wash[Random.Range(0, wash.Length)]);
                if (Time.time > nextCreak)
                {
                    hull.Play();
                    nextCreak = Time.time + Random.Range(18f, 32f);
                    workLight.intensity = level * .53f;
                    yield return new WaitForSeconds(.13f);
                    workLight.intensity = level;
                }
                yield return new WaitForSeconds(Random.Range(2.8f, 5.4f));
            }
        }
    }
}
